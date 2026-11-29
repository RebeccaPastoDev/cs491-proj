"""Optional ROS 2 Humble read-only subscriber. Imported only in --source ros.

This module creates subscriptions only. It does not publish velocity,
request control authorization, call services, or interface with motor control.
"""
import os
import threading

from telemetry_cache import STREAMS


class ReadOnlyRosAdapter:
    def __init__(self, cache):
        self.cache = cache
        self.context = None
        self.executor = None
        self.node = None
        self.thread = None

    def start(self):
        # For initial simulated ROS testing, make accidental discovery of
        # physical rover nodes less likely. Not a substitute for physical isolation.
        if (os.environ.get("ROS_DOMAIN_ID") != "77" or
                os.environ.get("ROS_LOCALHOST_ONLY") != "1"):
            raise RuntimeError(
                "Initial ROS tests require ROS_DOMAIN_ID=77 and "
                "ROS_LOCALHOST_ONLY=1; physical rover must remain off")
        try:
            import rclpy
            from rclpy.context import Context
            from rclpy.node import Node
            from rclpy.executors import SingleThreadedExecutor
            from rclpy.qos import qos_profile_sensor_data, QoSProfile, ReliabilityPolicy
            from nav_msgs.msg import Odometry
            from sensor_msgs.msg import Imu, LaserScan
            from std_msgs.msg import UInt16, String
        except ImportError as exc:
            raise RuntimeError(
                "ROS 2 Humble/rclpy not available. Use --source synthetic on Windows."
            ) from exc

        self.context = Context()
        self.context.init(args=None)
        try:
            self.node = Node("unitybridge_read_only_telemetry", context=self.context)
            self.executor = SingleThreadedExecutor(context=self.context)
            self.executor.add_node(self.node)
            reliable = QoSProfile(depth=10, reliability=ReliabilityPolicy.RELIABLE)
            sensors = [
                (Odometry, "/odom_raw", "odometry"),
                (UInt16, "/battery", "battery"),
                (Imu, "/imu", "imu"),
                (LaserScan, "/scan", "lidar"),
            ]
            # Sensor-data QoS uses BEST_EFFORT, compatible with typical
            # sensor publishers; check offered QoS during actual integration.
            for msg_type, topic, stream in sensors:
                self.node.create_subscription(
                    msg_type, topic, self._callback(stream), qos_profile_sensor_data)
            for topic, stream in [
                ("/mission/status", "mission"),
                ("/control_state", "control"),
            ]:
                self.node.create_subscription(
                    String, topic, self._callback(stream), reliable)
            self.thread = threading.Thread(
                target=self.executor.spin,
                name="UnityBridge-read-only-ROS-spin",
                daemon=True,
            )
            self.thread.start()
        except Exception:
            self.stop()
            raise

    def _callback(self, stream):
        def receive(message):
            ok = self.cache.ingest(stream, message)
            if not ok:
                self.node.get_logger().warn(
                    "Discarded invalid %s sample; last known good may be stale"
                    % stream)
        return receive

    def stop(self):
        # Clean up once at process shutdown, not per WebSocket connection.
        if self.executor is not None:
            self.executor.shutdown()
        if self.thread is not None:
            self.thread.join(timeout=5)
        if self.node is not None:
            self.node.destroy_node()
        if self.context is not None and self.context.ok():
            self.context.shutdown()
        self.thread = None
        self.node = None
        self.executor = None
        self.context = None
