"""Planar mathematical mock rover, accepting *only* arbiter-approved output.

The 0.25-second receive watchdog is independent of arbiter-side timeouts.
No hardware actuation, no ROS library requirement, no obstacle handling.
"""
import math


class MockKinematics:
    CMD_TIMEOUT_S = 0.25
    MAX_LINEAR_MPS = 0.10
    MAX_ANGULAR_RPS = 0.30

    def __init__(self):
        self.x = self.y = self.yaw = 0.0
        self.linear = self.angular = 0.0
        self.last_approved_at = None
        self.expired = True

    def receive_approved(self, linear, angular, now_s, extra_axes=(0., 0., 0., 0.)):
        vals = (linear, angular, now_s) + tuple(extra_axes)
        if not all(type(n) in (float, int) and math.isfinite(n) for n in vals):
            self._stop()
            return False
        if (abs(linear) > self.MAX_LINEAR_MPS + 1e-9 or
                abs(angular) > self.MAX_ANGULAR_RPS + 1e-9 or
                any(v != 0 for v in extra_axes)):
            self._stop()
            return False
        self.linear, self.angular = float(linear), float(angular)
        self.last_approved_at = float(now_s)
        self.expired = False
        return True

    def _stop(self):
        self.linear = self.angular = 0.0
        self.expired = True
        self.last_approved_at = None

    def tick(self, now_s, dt_s):
        if not math.isfinite(dt_s) or dt_s <= 0 or dt_s > 0.15:
            self._stop()
            return
        if (self.last_approved_at is None or not math.isfinite(now_s)
                or now_s - self.last_approved_at > self.CMD_TIMEOUT_S
                or now_s < self.last_approved_at):
            self._stop()
        self.yaw += self.angular * dt_s
        self.x += self.linear * math.cos(self.yaw) * dt_s
        self.y += self.linear * math.sin(self.yaw) * dt_s
