"""Explicitly coordinate BOTH simulation authorizations and monitor completion.

Run only in isolated ROS domain 77. No service sends physical commands.
"""
import json
import os
import time

import rclpy
from rclpy.node import Node
from std_msgs.msg import String
from std_srvs.srv import Trigger


class SimAuthorization(Node):
    def __init__(self):
        super().__init__('arps_sim_authorization_coordinator')
        self.control = None
        self.mission = None
        self.create_subscription(String, '/control_state', self.on_control, 10)
        self.create_subscription(String, '/mission/status', self.on_mission, 10)
        self.control_clients = {name: self.create_client(Trigger, name) for name in (
            '/control/authorize_auto', '/mission/authorize', '/control/disarm')}

    def on_control(self, msg):
        try:
            self.control = json.loads(msg.data)
        except (TypeError, ValueError):
            self.control = None

    def on_mission(self, msg):
        try:
            self.mission = json.loads(msg.data)
        except (TypeError, ValueError):
            self.mission = None

    def until(self, pred, deadline_s):
        while time.monotonic() < deadline_s:
            rclpy.spin_once(self, timeout_sec=0.02)
            if pred():
                return True
        return False

    def call(self, name, timeout_s=2.0):
        cli = self.control_clients[name]
        if not cli.wait_for_service(timeout_sec=timeout_s):
            raise RuntimeError('Service not found: ' + name)
        f = cli.call_async(Trigger.Request())
        if not self.until(lambda: f.done(), time.monotonic() + timeout_s):
            raise RuntimeError('Timed out: ' + name)
        response = f.result()
        if response is None:
            raise RuntimeError('Failed service call: ' + name)
        return response

    def run(self, timeout_s=180):
        print('Waiting for READY path, idle arbiter, and fresh simulated odometry...')
        if not self.until(lambda: self.mission and self.mission.get('state') == 'READY'
                and self.control and self.control.get('state') == 'idle'
                and self.control.get('odometry_fresh') is True,
                time.monotonic() + 15):
            raise RuntimeError('No fresh READY simulation; do not authorize')
        auto = self.call('/control/authorize_auto')
        if not auto.success:
            raise RuntimeError('Arbiter denied simulation authorization')
        if not self.until(lambda: self.control and self.control.get('state') == 'auto',
                          time.monotonic() + 0.35):
            raise RuntimeError('Arbiter AUTO state not observed; disarm before retry')
        local = self.call('/mission/authorize', timeout_s=2.0)
        if not local.success:
            raise RuntimeError('Follower denied simulation authorization: ' + local.message)
        print('PASS: explicit arbiter + Path Follower authorization')
        until = time.monotonic() + timeout_s
        while time.monotonic() < until:
            rclpy.spin_once(self, timeout_sec=0.05)
            if self.mission and self.mission.get('state') == 'COMPLETED':
                print('PASS: follower COMPLETED')
                # Disarm only when still in auto; avoid cancelling a manual takeover.
                if self.control and self.control.get('state') == 'auto':
                    self.call('/control/disarm')
                print('SIMULATION COMPLETED: approved velocity is now zero')
                return
            if self.control and self.control.get('state') in ('manual', 'stop_latched'):
                raise RuntimeError('Manual takeover or STOP: follower must not auto-resume')
            if self.mission and self.mission.get('state') in ('FAULT', 'CANCELLED'):
                raise RuntimeError('Follower stopped: ' + str(self.mission.get('reason')))
        raise RuntimeError('Simulated mission time limit exceeded')


def main(args=None):
    if os.getenv('ROS_DOMAIN_ID') != '77' or os.getenv('ROS_LOCALHOST_ONLY') != '1':
        raise SystemExit('Isolated ROS simulation only')
    rclpy.init(args=args)
    node = SimAuthorization()
    try:
        node.run()
    finally:
        # No unconditional disarm here: a human manual takeover may now own motion.
        # The arbiter itself owns its 0.5-second command watchdog.
        node.destroy_node()
        if rclpy.ok():
            rclpy.shutdown()


if __name__ == '__main__':
    main()
