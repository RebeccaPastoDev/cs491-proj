"""Isolated ROS 2 mock rover. ONLY subscribes to arbiter-approved test output.

The physical rover is NEVER used. A separate local command reception
watchdog stops the mock if arbiter messages cease for >0.25 s.
"""
import math
import os
import time

import rclpy
from rclpy.node import Node
from rclpy.qos import qos_profile_sensor_data
from geometry_msgs.msg import PoseStamped, Twist
from nav_msgs.msg import Odometry, Path
from .mock_kinematics import MockKinematics


class MockRover(Node):
    def __init__(self):
        super().__init__('arps_mock_rover')
        if (os.getenv('ROS_DOMAIN_ID') != '77'
                or os.getenv('ROS_LOCALHOST_ONLY') != '1'):
            raise RuntimeError('Refusing mock run outside isolated ROS domain 77/localhost')
        self.model = MockKinematics()
        self.last_tick = time.monotonic()
        self.ticks = 0
        self.path_sent = False
        self.declare_parameter('publish_sample_path', True)
        self.publish_sample_path = bool(self.get_parameter('publish_sample_path').value)
        self.odom_pub = self.create_publisher(Odometry, '/odom_raw', qos_profile_sensor_data)
        self.path_pub = self.create_publisher(Path, '/mission/path', 10)
        self.cmd_sub = self.create_subscription(
            Twist, '/cmd_vel_arbiter_test', self._on_approved_cmd, 1)
        self.timer = self.create_timer(0.05, self._on_tick)
        self.get_logger().info('SIMULATION ONLY: subscribing exclusively to /cmd_vel_arbiter_test')

    def _on_approved_cmd(self, msg):
        self.model.receive_approved(
            msg.linear.x, msg.angular.z, time.monotonic(),
            (msg.linear.y, msg.linear.z, msg.angular.x, msg.angular.y))

    def _send_path(self):
        path = Path()
        path.header.frame_id = 'odom_frame'
        path.header.stamp = self.get_clock().now().to_msg()
        for x, y in [(0., 0.), (0.6, 0.), (0.6, 0.5), (1.2, 0.5)]:
            pose = PoseStamped()
            pose.header.frame_id = 'odom_frame'
            pose.header.stamp = path.header.stamp
            pose.pose.position.x = x
            pose.pose.position.y = y
            pose.pose.orientation.w = 1.0
            path.poses.append(pose)
        self.path_pub.publish(path)
        self.get_logger().info('Example path published; authorization must be explicit')

    def _on_tick(self):
        now = time.monotonic()
        dt = min(0.10, max(0.001, now - self.last_tick))
        self.last_tick = now
        self.model.tick(now, dt)
        odom = Odometry()
        odom.header.stamp = self.get_clock().now().to_msg()
        odom.header.frame_id = 'odom_frame'
        odom.child_frame_id = 'base_link'
        odom.pose.pose.position.x = self.model.x
        odom.pose.pose.position.y = self.model.y
        odom.pose.pose.orientation.z = math.sin(self.model.yaw / 2)
        odom.pose.pose.orientation.w = math.cos(self.model.yaw / 2)
        odom.twist.twist.linear.x = self.model.linear
        odom.twist.twist.angular.z = self.model.angular
        self.odom_pub.publish(odom)
        self.ticks += 1
        if (self.publish_sample_path and not self.path_sent
                and self.ticks >= 30 and self.count_subscribers('/mission/path') > 0):
            self.path_sent = True
            self._send_path()
        if self.ticks % 100 == 0:
            self.get_logger().info('Mock pose: x=%.3f y=%.3f; cmd_stale=%s' %
                                   (self.model.x, self.model.y, self.model.expired))


def main(args=None):
    rclpy.init(args=args)
    node = None
    try:
        node = MockRover()
        rclpy.spin(node)
    except KeyboardInterrupt:
        pass
    finally:
        if node is not None:
            node.destroy_node()
        if rclpy.ok():
            rclpy.shutdown()


if __name__ == '__main__':
    main()
