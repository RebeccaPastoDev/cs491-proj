"""Persistent Unity-to-ROS mission interface for isolated simulation."""

import os
import math
import json
import time
import asyncio

from rclpy.node import Node
from nav_msgs.msg import Path
from geometry_msgs.msg import PoseStamped
from std_msgs.msg import String
from std_srvs.srv import Trigger


class RosMissionAdapter(Node):
    def __init__(self, context=None):
        # Physical autonomous execution is intentionally prohibited.
        if (os.getenv("ROS_DOMAIN_ID") != "77"
                or os.getenv("ROS_LOCALHOST_ONLY") != "1"):
            raise RuntimeError("Isolated simulation required")

        super().__init__("unitybridge_mission_adapter", context=context)

        self.path_publisher = self.create_publisher(
            Path, "/mission/path", 10)

        self.control = None
        self.mission = None
        self.control_received = 0.0
        self.mission_received = 0.0
        self.active_mission_id = None
        self.seen_mission_ids = set()

        self.create_subscription(
            String, "/control_state", self.on_control, 10)
        self.create_subscription(
            String, "/mission/status", self.on_mission, 10)

        self.control_clients = {
            name: self.create_client(Trigger, name)
            for name in (
                "/control/authorize_auto",
                "/mission/authorize",
                "/mission/cancel",
                "/control/disarm",
            )
        }

    def publish_path(self, points):
        """Forward validated ROS coordinates to the Path Follower."""
        if not 2 <= len(points) <= 1000:
            raise ValueError("Invalid waypoint count")

        if self.count_subscribers("/mission/path") == 0:
            raise RuntimeError("Path Follower unavailable")

        path = Path()
        path.header.frame_id = "odom_frame"
        path.header.stamp = self.get_clock().now().to_msg()

        for x, y in points:
            if not math.isfinite(x) or not math.isfinite(y):
                raise ValueError("Non-finite waypoint")

            pose = PoseStamped()
            pose.header = path.header
            pose.pose.position.x = float(x)
            pose.pose.position.y = float(y)
            pose.pose.orientation.w = 1.0
            path.poses.append(pose)

        self.path_publisher.publish(path)

    def on_control(self, msg):
        try:
            data = json.loads(msg.data)
            if not isinstance(data, dict):
                raise ValueError("Invalid control state")
            self.control = data
            self.control_received = time.monotonic()
        except (TypeError, ValueError):
            self.control = None

    def on_mission(self, msg):
        try:
            data = json.loads(msg.data)
            if not isinstance(data, dict):
                raise ValueError("Invalid mission state")
            self.mission = data
            self.mission_received = time.monotonic()
        except (TypeError, ValueError):
            self.mission = None

    def feedback_fresh(self):
        # Authorization requires recent feedback from both ROS nodes.
        now = time.monotonic()
        return (
            self.control is not None
            and self.mission is not None
            and now - self.control_received <= 1.0
            # Mission status is published at approximately 1 Hz.
            and now - self.mission_received <= 2.0
            and self.control.get("physical_execution_enabled") is False
        )

    async def wait_until(self, predicate, timeout=5.0):
        """Wait for ROS feedback without blocking WebSocket telemetry."""
        deadline = time.monotonic() + timeout
        while time.monotonic() < deadline:
            if predicate():
                return True
            await asyncio.sleep(0.02)
        return False

    async def call_service(self, name, timeout=2.0):
        client = self.control_clients[name]

        if not await self.wait_until(client.service_is_ready, timeout):
            raise RuntimeError("Service unavailable: " + name)

        future = client.call_async(Trigger.Request())

        if not await self.wait_until(future.done, timeout):
            future.cancel()
            raise RuntimeError("Service timeout: " + name)

        response = future.result()
        if response is None or not response.success:
            reason = response.message if response else "No response"
            raise RuntimeError(name + ": " + reason)

        return response

    def ready_for_mission(self):
        return (
            self.feedback_fresh()
            and self.control.get("state") == "idle"
            and self.control.get("odometry_fresh") is True
            and self.mission.get("state") in (
                "IDLE", "COMPLETED", "CANCELLED", "FAULT")
        )

    def auto_authorized(self):
        return (
            self.feedback_fresh()
            and self.control.get("state") == "auto"
            and self.control.get("odometry_fresh") is True
        )

    async def execute_mission(self, mission_id, points):
        """Execute one validated mission in isolated simulation."""

        if self.active_mission_id is not None:
            raise RuntimeError("Another mission is already running")

        if mission_id in self.seen_mission_ids:
            raise RuntimeError("Duplicate mission ID")

        if not self.ready_for_mission():
            raise RuntimeError("Simulation is not ready for a new mission")

        self.active_mission_id = mission_id
        self.seen_mission_ids.add(mission_id)
        path_submitted = False
        authorization_attempted = False

        try:
            submitted_at = time.monotonic()
            self.publish_path(points)
            path_submitted = True

            # Require new follower feedback after path publication.
            ready = await self.wait_until(
                lambda: self.ready_path(points, submitted_at),
                timeout=8.0)

            if not ready:
                raise RuntimeError("Path Follower did not become READY")

            authorization_attempted = True
            await self.call_service("/control/authorize_auto")

            if not await self.wait_until(self.auto_authorized, 1.0):
                raise RuntimeError("Arbiter AUTO state not confirmed")

            await self.call_service("/mission/authorize")

            deadline = time.monotonic() + 180.0

            while time.monotonic() < deadline:
                if not self.feedback_fresh():
                    raise RuntimeError("Mission feedback became stale")

                control_state = self.control.get("state")
                mission_state = self.mission.get("state")

                if control_state in ("manual", "stop_latched"):
                    raise RuntimeError("Mission interrupted by operator")

                if mission_state == "COMPLETED":
                    print("Mission completed:", mission_id)
                    return

                if mission_state in ("FAULT", "CANCELLED"):
                    raise RuntimeError(
                        "Mission terminated: " + mission_state)

                if control_state != "auto":
                    raise RuntimeError("Autonomous authorization lost")

                await asyncio.sleep(0.05)

            raise RuntimeError("Mission execution timed out")

        finally:
            try:
                if path_submitted:
                    if not (
                        self.feedback_fresh()
                        and self.mission.get("state") == "COMPLETED"
                    ):
                        try:
                            await self.call_service("/mission/cancel")
                        except Exception as exc:
                            print("Mission cancellation failed:", exc)

                # Never intentionally disarm an operator's manual takeover.
                if (
                    authorization_attempted
                    and self.feedback_fresh()
                    and self.control.get("state") == "auto"
                ):
                    try:
                        await self.call_service("/control/disarm")
                    except Exception as exc:
                        print("Arbiter disarm failed:", exc)
            finally:
                self.active_mission_id = None

    def ready_path(self, points, submitted_at):
        return (
            self.feedback_fresh()
            and self.mission_received > submitted_at
            and self.mission.get("state") == "READY"
            and self.mission.get("waypoint_count") == len(points)
            and self.control.get("state") == "idle"
            and self.control.get("odometry_fresh") is True
        )
