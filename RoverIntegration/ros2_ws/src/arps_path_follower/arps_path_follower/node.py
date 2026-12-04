"""ROS 2 Humble wrapper for isolated simulation; never sends /cmd_vel.

Provisional interfaces defined by Fetch Water Developer Handoff (Nov 25, 2026):
 /mission/path   nav_msgs/Path        odom_frame, meters
 /odom_raw       nav_msgs/Odometry    odom_frame, meters
 /cmd_vel_auto   geometry_msgs/Twist  *request*, not hardware control
 /mission/status std_msgs/String     provisional JSON-in-String

Simulation-only extra interfaces (not agreed team protocol):
 /mission/authorize std_srvs/Trigger
 /mission/cancel    std_srvs/Trigger
"""
import json
import math
import os
import time

import rclpy
from geometry_msgs.msg import Twist
from nav_msgs.msg import Odometry, Path
from rclpy.node import Node
from rclpy.qos import qos_profile_sensor_data
from std_msgs.msg import String
from std_srvs.srv import Trigger

from .controller import Config, PathFollower, State, ZERO
from .arbiter_gate import ArbiterGate


class PathFollowerNode(Node):
    def __init__(self):
        super().__init__('arps_path_follower')
        def param(name, default):
            self.declare_parameter(name, default)
            return self.get_parameter(name).value

        self.enable_motion = bool(param('enable_motion', False))
        self.expected_frame = str(param('expected_frame', 'odom_frame'))
        self.simulation_only = bool(param('simulation_only', True))
        # Do not expose an enable-hardware mode: it must be developed by the rover lead.
        cfg = Config(
            arrival_tolerance_m=float(param('arrival_tolerance_m', 0.12)),
            rotate_first_threshold_rad=float(param('rotate_first_threshold_rad', 0.20)),
            max_linear_mps=float(param('max_linear_mps', 0.10)),
            max_angular_rps=float(param('max_angular_rps', 0.30)),
            linear_gain=float(param('linear_gain', 0.70)),
            angular_gain=float(param('angular_gain', 1.20)),
            odometry_timeout_s=float(param('odometry_timeout_s', 1.0)),
        )
        self.follower = PathFollower(cfg)
        self.arbiter_gate = ArbiterGate(timeout_s=float(param('control_state_timeout_s', 0.30)))
        # Only publish non-zero motion within a deliberately isolated local DDS demo.
        self.isolated = (self.simulation_only and
                         os.environ.get('ROS_LOCALHOST_ONLY') == '1' and
                         os.environ.get('ROS_DOMAIN_ID') == '77')
        if not self.isolated:
            self.get_logger().warning(
                'Simulation guard missing: require ROS_LOCALHOST_ONLY=1, ROS_DOMAIN_ID=77. '
                'Velocity output permanently inhibited for this process.')
        if not self.enable_motion:
            self.get_logger().warning('enable_motion=false: velocity output inhibited')

        self.cmd_pub = self.create_publisher(Twist, '/cmd_vel_auto', 10)
        self.status_pub = self.create_publisher(String, '/mission/status', 10)
        self.path_sub = self.create_subscription(Path, '/mission/path', self._path_cb, 10)
        self.odom_sub = self.create_subscription(Odometry, '/odom_raw', self._odom_cb,
                                                 qos_profile_sensor_data)
        self.control_state_sub = self.create_subscription(
            String, '/control_state', self._control_state_cb, 10)
        self.authorize_srv = self.create_service(Trigger, '/mission/authorize', self._authorize_cb)
        self.cancel_srv = self.create_service(Trigger, '/mission/cancel', self._cancel_cb)
        self.timer = self.create_timer(0.1, self._tick)
        self._last_status_s = 0.0
        self._last_status_text = ''
        self._send_zero()
        self._publish_status(force=True)
        self.get_logger().info('Follower ready (sim only). Both mission and arbiter authorization required.')

    @staticmethod
    def _now():
        return time.monotonic()

    def _send_zero(self):
        self.cmd_pub.publish(Twist())

    def _publish_status(self, force=False):
        now = self._now()
        body = self.follower.snapshot()
        body['arbiter_state'] = self.arbiter_gate.state
        body['arbiter_gate'] = self.arbiter_gate.check(now).reason
        body['schema_note'] = 'provisional status JSON; team contract pending'
        payload = json.dumps(body, sort_keys=True)
        if force or payload != self._last_status_text or now - self._last_status_s >= 1:
            msg = String()
            msg.data = payload
            self.status_pub.publish(msg)
            self._last_status_text = payload
            self._last_status_s = now

    def _control_state_cb(self, msg: String):
        """Never automatically reauthorize on a state transition to AUTO."""
        now = self._now()
        self.arbiter_gate.update(msg.data, now)
        gate = self.arbiter_gate.check(now)
        if self.follower.state == State.ACTIVE and not gate.allowed:
            self.follower.revoke_authorization()
            self._send_zero()
            self._publish_status(force=True)

    def _path_cb(self, msg: Path):
        # Every new path disarms an existing mission, even when it is invalid.
        self._send_zero()
        if msg.header.frame_id != self.expected_frame:
            self.follower.set_path((), frame='invalid')
        elif any(ps.header.frame_id not in ('', self.expected_frame) for ps in msg.poses):
            self.follower.set_path((), frame='invalid')
        else:
            pts = [(ps.pose.position.x, ps.pose.position.y) for ps in msg.poses]
            self.follower.set_path(pts, frame='odom_frame')
        self._publish_status(force=True)

    def _odom_cb(self, msg: Odometry):
        if msg.header.frame_id != self.expected_frame:
            self.follower._fault('invalid odometry frame')
            self._send_zero()
            self._publish_status(force=True)
            return
        p = msg.pose.pose.position
        q = msg.pose.pose.orientation
        components = (q.x, q.y, q.z, q.w)
        norm = math.sqrt(sum(float(v) ** 2 for v in components))
        if not math.isfinite(norm) or norm < 1e-6 or not all(math.isfinite(v) for v in components):
            self.follower._fault('invalid odometry orientation quaternion')
            self._send_zero()
            self._publish_status(force=True)
            return
        qx, qy, qz, qw = (v / norm for v in components)
        yaw = math.atan2(2*(qw*qz + qx*qy), 1 - 2*(qy*qy + qz*qz))
        self.follower.update_odom(float(p.x), float(p.y), yaw, self._now())

    def _authorize_cb(self, _request, response):
        if not (self.enable_motion and self.isolated):
            response.success = False
            response.message = 'simulation guard or enable_motion is disabled'
        else:
            gate = self.arbiter_gate.check(self._now())
            if not gate.allowed:
                response.success = False
                response.message = 'arbiter authorization required: ' + gate.reason
            else:
                response.success = self.follower.authorize(self._now())
                response.message = self.follower.reason
        if not response.success:
            self._send_zero()
        self._publish_status(force=True)
        return response

    def _cancel_cb(self, _request, response):
        self.follower.cancel()
        self._send_zero()
        self._publish_status(force=True)
        response.success = True
        response.message = 'cancelled and zero velocity requested; new path needed'
        return response

    def _tick(self):
        command = self.follower.step(self._now())
        gate = self.arbiter_gate.check(self._now())
        if not (self.enable_motion and self.isolated and gate.allowed):
            if self.follower.state == State.ACTIVE:
                self.follower.revoke_authorization()
            command = ZERO
        twist = Twist()  # all unpopulated fields stay exactly zero
        twist.linear.x = float(command.linear_mps)
        twist.angular.z = float(command.angular_rps)
        self.cmd_pub.publish(twist)
        self._publish_status()

    def destroy_node(self):
        self._send_zero()
        return super().destroy_node()


def main(args=None):
    rclpy.init(args=args)
    node = None
    try:
        node = PathFollowerNode()
        rclpy.spin(node)
    except KeyboardInterrupt:
        pass
    finally:
        if node is not None:
            node.destroy_node()
        rclpy.shutdown()


if __name__ == '__main__':
    main()
