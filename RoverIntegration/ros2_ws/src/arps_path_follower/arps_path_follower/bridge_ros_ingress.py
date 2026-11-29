"""One-shot *local*, test-only UnityBridge WebSocket -> ROS /mission/path.

No automatic authorization, /cmd_vel output, live odometry forwarding,
or hardware control. Mission ACK means validation only.
"""
import argparse
import asyncio
import json
import os
import time
from pathlib import Path as FilePath

import rclpy
from rclpy.node import Node
from nav_msgs.msg import Path
from geometry_msgs.msg import PoseStamped
from std_msgs.msg import String

from .bridge_contract import load_mission, request_validated_path


class OneShotPathPublisher(Node):
    def __init__(self):
        super().__init__('unity_bridge_ros_ingress_test')
        self.publisher = self.create_publisher(Path, '/mission/path', 10)
        self.status = None
        self.create_subscription(String, '/mission/status', self._on_status, 10)

    def _on_status(self, msg):
        try:
            self.status = json.loads(msg.data)
        except (TypeError, json.JSONDecodeError):
            self.status = None

    def publish_once(self, points):
        deadline = time.monotonic() + 8
        while self.count_subscribers('/mission/path') == 0 and time.monotonic() < deadline:
            rclpy.spin_once(self, timeout_sec=0.1)
        if self.count_subscribers('/mission/path') == 0:
            raise RuntimeError('Path Follower ROS subscriber not found')
        path = Path()
        path.header.frame_id = 'odom_frame'
        path.header.stamp = self.get_clock().now().to_msg()
        for x, y in points:
            ps = PoseStamped()
            ps.header = path.header
            ps.pose.position.x = float(x)
            ps.pose.position.y = float(y)
            ps.pose.orientation.w = 1.0
            path.poses.append(ps)
        self.publisher.publish(path)
        deadline = time.monotonic() + 8
        while time.monotonic() < deadline:
            rclpy.spin_once(self, timeout_sec=0.1)
            if (self.status is not None and self.status.get('state') == 'READY'
                    and self.status.get('waypoint_count') == len(points)):
                print('PASS: UnityBridge ACK converted into ROS /mission/path')
                print('PASS: follower reports READY (not yet authorized)')
                return
        raise RuntimeError('Follower did not acknowledge the path via /mission/status')


def main(argv=None):
    if (os.getenv('ROS_DOMAIN_ID') != '77'
            or os.getenv('ROS_LOCALHOST_ONLY') != '1'):
        raise SystemExit('SIMULATION GUARD: set ROS_DOMAIN_ID=77 and ROS_LOCALHOST_ONLY=1')
    parser = argparse.ArgumentParser()
    parser.add_argument('--uri', default='ws://127.0.0.1:8765')
    parser.add_argument('--mission', default=str(FilePath(__file__).parent / 'sample_mission.json'))
    args = parser.parse_args(argv)
    mission = load_mission(args.mission)
    points = asyncio.run(request_validated_path(args.uri, mission))
    print('PASS: Received %s validated ROS coordinates; physical execution disabled' % len(points))
    rclpy.init()
    node = OneShotPathPublisher()
    try:
        node.publish_once(points)
    finally:
        node.destroy_node()
        if rclpy.ok():
            rclpy.shutdown()
    print('ROS-BACKED UNITYBRIDGE MISSION INGESTION PASSED (NO MOTION AUTHORIZATION)')


if __name__ == '__main__':
    main()
