"""Drive one exported A* route through the control arbiter (raised-wheel test).

Publishes only /cmd_vel_auto. The arbiter decides what reaches /cmd_vel.
"""
import json
import math
import os
import signal
import sys
import time

import rclpy
from geometry_msgs.msg import Twist
from nav_msgs.msg import Odometry
from rclpy.qos import qos_profile_sensor_data
from std_msgs.msg import String
from std_srvs.srv import Trigger

sys.path.insert(0, os.environ.get(
    "FOLLOWER_SRC",
    "/root/RoverIntegration-Working/ros2_ws/src/arps_path_follower"))
from arps_path_follower.controller import Config, PathFollower, State

MIN_SPACING_M = 0.03
COUNTDOWN_S = 10
STALL_S = 10.0


def load_route(path):
    with open(path, encoding="utf-8-sig") as stream:
        raw = json.load(stream)["points"]
    points = [(float(p["forward"]), float(p["left"])) for p in raw]
    if len(points) < 2 or not all(math.isfinite(v) for p in points for v in p):
        raise SystemExit("Route file is empty or invalid")
    thinned = [points[0]]
    for point in points[1:-1]:
        if math.dist(point, thinned[-1]) >= MIN_SPACING_M:
            thinned.append(point)
    thinned.append(points[-1])
    if len(thinned) > 1000:
        raise SystemExit("Route has more than 1000 points; use a shorter one")
    return thinned


def to_odom(points, pose):
    x0, y0, yaw = pose
    c, s = math.cos(yaw), math.sin(yaw)
    return [(x0 + f * c - l * s, y0 + f * s + l * c) for f, l in points]


class Runner:
    def __init__(self):
        self.node = rclpy.create_node("arps_route_runner")
        self.pose = None
        self.pose_at = 0.0
        self.control = {}
        self.control_at = 0.0
        self.publisher = self.node.create_publisher(Twist, "/cmd_vel_auto", 1)
        self.node.create_subscription(
            Odometry, "/odom_raw", self.on_odom, qos_profile_sensor_data)
        self.node.create_subscription(
            String, "/control_state", self.on_control, 10)
        self.authorize = self.node.create_client(Trigger, "/control/authorize_auto")
        self.disarm = self.node.create_client(Trigger, "/control/disarm")

    def on_odom(self, msg):
        p = msg.pose.pose.position
        q = msg.pose.pose.orientation
        yaw = math.atan2(2 * (q.w * q.z + q.x * q.y),
                         1 - 2 * (q.y * q.y + q.z * q.z))
        self.pose = (p.x, p.y, yaw)
        self.pose_at = time.monotonic()

    def on_control(self, msg):
        self.control = json.loads(msg.data)
        self.control_at = time.monotonic()

    def spin_for(self, seconds):
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            rclpy.spin_once(self.node, timeout_sec=0.02)

    def ready(self):
        now = time.monotonic()
        return (self.pose is not None and now - self.pose_at <= 1.0
                and now - self.control_at <= 1.0
                and self.control.get("state") == "idle"
                and self.control.get("odometry_fresh") is True)

    def send(self, linear=0.0, angular=0.0):
        msg = Twist()
        msg.linear.x = float(linear)
        msg.angular.z = float(angular)
        self.publisher.publish(msg)

    def call(self, client):
        if not client.wait_for_service(timeout_sec=2.0):
            return None
        future = client.call_async(Trigger.Request())
        end = time.monotonic() + 2.0
        while not future.done() and time.monotonic() < end:
            rclpy.spin_once(self.node, timeout_sec=0.02)
        return future.result() if future.done() else None


def run(runner, route, ask=input, armed=False):
    runner.spin_for(3.0)
    if not runner.ready():
        return "NOT READY: need fresh odometry and arbiter state idle. " + str(runner.control)

    length = sum(math.dist(a, b) for a, b in zip([(0.0, 0.0)] + route, route))
    print("Route: %d points, %.2f m, at least %.0f seconds" %
          (len(route), length, length / 0.05))
    if not armed and ask("Wheels raised and hand on power switch? Type GO: ").strip() != "GO":
        return "Cancelled; nothing sent"

    stop = {"requested": False}
    signal.signal(signal.SIGINT, lambda *_: stop.update(requested=True))
    for remaining in range(0 if armed else COUNTDOWN_S, 0, -1):
        print("Click into the Unity Game view... %d" % remaining, flush=True)
        runner.spin_for(1.0)
        if stop["requested"]:
            return "Cancelled; nothing sent"

    runner.spin_for(1.0)
    if not runner.ready():
        return "NOT READY after countdown: " + str(runner.control)

    follower = PathFollower(Config(
        arrival_tolerance_m=0.05, max_linear_mps=0.05,
        max_angular_rps=0.15, odometry_timeout_s=1.0))
    if not follower.set_path(to_odom(route, runner.pose)):
        return "Route rejected: " + follower.reason

    try:
        reply = runner.call(runner.authorize)
        if reply is None or not reply.success:
            return "Arbiter refused: " + (reply.message if reply else "no reply")
        follower.update_odom(*runner.pose, runner.pose_at)
        if not follower.authorize(time.monotonic()):
            return "Follower refused: " + follower.reason

        deadline = time.monotonic() + 3 * length / 0.05 + 60
        confirmed = False
        started = time.monotonic()
        next_send = 0.0
        moved_pose, moved_at = runner.pose, time.monotonic()
        last_report = 0.0
        runner.send()
        while True:
            rclpy.spin_once(runner.node, timeout_sec=0.02)
            now = time.monotonic()
            if stop["requested"]:
                return "STOPPED by Ctrl+C"
            if now > deadline:
                return "STOPPED: time limit"
            state = runner.control.get("state")
            if state == "auto":
                confirmed = True
            elif confirmed:
                return "STOPPED by arbiter: %s (%s)" % (state, runner.control.get("reason"))
            elif now - started > 1.0:
                return "STOPPED: arbiter never reported auto"
            if now - runner.control_at > 1.0:
                return "STOPPED: lost arbiter status"
            if now < next_send:
                continue
            next_send = now + 0.05
            follower.update_odom(*runner.pose, runner.pose_at)
            command = follower.step(now)
            runner.send(command.linear_mps, command.angular_rps)
            if follower.state == State.COMPLETED:
                return "COMPLETED: all waypoints reached"
            if follower.state == State.FAULT:
                return "STOPPED: " + follower.reason
            if (math.dist(runner.pose[:2], moved_pose[:2]) > 0.01
                    or abs(runner.pose[2] - moved_pose[2]) > 0.05):
                moved_pose, moved_at = runner.pose, now
            elif now - moved_at > STALL_S:
                return "STOPPED: odometry not changing while commanding movement"
            if now - last_report >= 2.0:
                last_report = now
                print("waypoint %d/%d" % (follower.index, len(follower.path)), flush=True)
    finally:
        for _ in range(5):
            runner.send()
            time.sleep(0.05)
        runner.call(runner.disarm)


def main():
    if (os.environ.get("ROS_DOMAIN_ID") != "20"
            or os.environ.get("ROS_LOCALHOST_ONLY") != "0"):
        raise SystemExit("Requires ROS domain 20, localhost-only 0")
    route = load_route(sys.argv[1])
    rclpy.init()
    runner = Runner()
    try:
        print(run(runner, route, armed="--armed" in sys.argv[2:]), flush=True)
    finally:
        runner.node.destroy_node()
        rclpy.shutdown()


if __name__ == "__main__":
    main()
