"""Passive ROS 2 integration observer for SIMULATION ONLY.

Run before authorizing the mission. Checks ROS topics, limits and terminal
STOP. Does not command hardware or grant any authorization.
"""
import json
import os
import time

import rclpy
from rclpy.node import Node
from rclpy.qos import qos_profile_sensor_data
from geometry_msgs.msg import Twist
from nav_msgs.msg import Odometry
from std_msgs.msg import String


class PipelineObserver(Node):
    def __init__(self):
        super().__init__('arps_pipeline_observer')
        self.mission = None
        self.control = None
        self.approved = (0., 0.)
        self.odom = None
        self.nonzero_approved = 0
        self.path_active_seen = False
        self.errors = []
        self.create_subscription(Twist, '/cmd_vel_arbiter_test', self.on_approved, 1)
        self.create_subscription(String, '/control_state', self.on_control, 10)
        self.create_subscription(String, '/mission/status', self.on_mission, 10)
        self.create_subscription(Odometry, '/odom_raw', self.on_odom, qos_profile_sensor_data)

    def on_approved(self, msg):
        extra = (msg.linear.y, msg.linear.z, msg.angular.x, msg.angular.y)
        v, w = msg.linear.x, msg.angular.z
        if (abs(v) > .10 + 1e-9 or abs(w) > .30 + 1e-9
                or any(x != 0. for x in extra)):
            self.errors.append('Unsafe approved velocity')
        self.approved = (v, w)
        if abs(v) > 1e-5 or abs(w) > 1e-5:
            self.nonzero_approved += 1

    def on_control(self, msg):
        try:
            self.control = json.loads(msg.data)
            if self.control.get('physical_execution_enabled') is not False:
                self.errors.append('Control_state physical execution flag changed')
        except json.JSONDecodeError:
            self.errors.append('Invalid control_state JSON')

    def on_mission(self, msg):
        try:
            self.mission = json.loads(msg.data)
            if self.mission.get('state') == 'ACTIVE':
                self.path_active_seen = True
        except json.JSONDecodeError:
            self.errors.append('Invalid mission status JSON')

    def on_odom(self, msg):
        self.odom = (msg.pose.pose.position.x, msg.pose.pose.position.y)

    def run(self, max_s=180.0):
        print('Listening for ROS 2 isolated mission. Authorize in another terminal.')
        deadline = time.monotonic() + max_s
        completed_at = None
        while time.monotonic() < deadline:
            rclpy.spin_once(self, timeout_sec=.05)
            if self.get_publishers_info_by_topic('/cmd_vel'):
                raise RuntimeError('Detected unexpected physical /cmd_vel publisher!')
            if self.errors:
                raise RuntimeError('; '.join(self.errors))
            if self.mission and self.mission.get('state') in ('FAULT', 'CANCELLED'):
                raise RuntimeError('Follower ended: ' + self.mission.get('state'))
            if self.mission and self.mission.get('state') == 'COMPLETED':
                if completed_at is None:
                    completed_at = time.monotonic()
                if time.monotonic() - completed_at > .35:
                    if not self.path_active_seen or not self.nonzero_approved:
                        raise RuntimeError('No real simulated movement was observed')
                    if self.approved != (0., 0.):
                        raise RuntimeError('Nonzero final approved velocity')
                    print('PASS: real ROS 2 feedback and arbiter-approved mock movement')
                    print('PASS: mission COMPLETED; /cmd_vel_arbiter_test is zero')
                    print('PASS: no /cmd_vel publishers')
                    print('Last mock odometry:', self.odom)
                    print('ROS 2 ISOLATED PIPELINE OBSERVATION PASSED')
                    return
        raise TimeoutError('ROS integration did not finish in time')


def main(args=None):
    if (os.getenv('ROS_DOMAIN_ID') != '77'
            or os.getenv('ROS_LOCALHOST_ONLY') != '1'):
        raise SystemExit('ROS isolated simulation only: domain 77 / localhost')
    rclpy.init(args=args)
    node = PipelineObserver()
    try:
        node.run()
    finally:
        node.destroy_node()
        if rclpy.ok():
            rclpy.shutdown()


if __name__ == '__main__':
    main()
