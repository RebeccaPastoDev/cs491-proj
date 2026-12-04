"""ROS-independent, planar, safety-first waypoint follower.

Units: positions in meters (odom_frame), yaw in radians, velocities in m/s
and rad/s. The output is a *request* for an isolated simulated robot. It is
not a motor command or hardware authorization.
"""
from dataclasses import dataclass
from enum import Enum
from math import atan2, cos, hypot, isfinite, pi, sin
from typing import Iterable, Tuple

# Provisional bounds from the 2026-11-25 handoff. NOT hardware validated.
HARD_LINEAR_LIMIT_MPS = 0.10
HARD_ANGULAR_LIMIT_RPS = 0.30


class State(str, Enum):
    IDLE = 'IDLE'
    READY = 'READY'
    ACTIVE = 'ACTIVE'
    COMPLETED = 'COMPLETED'
    CANCELLED = 'CANCELLED'
    FAULT = 'FAULT'


@dataclass(frozen=True)
class Config:
    arrival_tolerance_m: float = 0.12
    rotate_first_threshold_rad: float = 0.20
    max_linear_mps: float = 0.10
    max_angular_rps: float = 0.30
    linear_gain: float = 0.70
    angular_gain: float = 1.20
    odometry_timeout_s: float = 1.0
    max_waypoints: int = 1000

    def __post_init__(self):
        values = (self.arrival_tolerance_m, self.rotate_first_threshold_rad,
                  self.max_linear_mps, self.max_angular_rps,
                  self.linear_gain, self.angular_gain, self.odometry_timeout_s)
        if not all(isfinite(v) and v > 0 for v in values):
            raise ValueError('all controller parameters must be finite and positive')
        if self.max_linear_mps > HARD_LINEAR_LIMIT_MPS or self.max_angular_rps > HARD_ANGULAR_LIMIT_RPS:
            raise ValueError('requested speed exceeds provisional simulation hard limit')
        if self.rotate_first_threshold_rad >= pi:
            raise ValueError('rotate threshold must be below pi radians')
        if not isinstance(self.max_waypoints, int) or self.max_waypoints <= 0:
            raise ValueError('max_waypoints must be a positive integer')


@dataclass(frozen=True)
class Velocity:
    linear_mps: float = 0.0
    angular_rps: float = 0.0


ZERO = Velocity()


def wrap_angle(angle_rad: float) -> float:
    """Shortest signed planar heading difference in [-pi, pi]."""
    return atan2(sin(angle_rad), cos(angle_rad))


def clamp(value: float, limit: float) -> float:
    return max(-limit, min(limit, value))


class PathFollower:
    """Explicitly-authorized path follower; no automatic resume after faults.

    A path replacement resets authorization. Cancellation requires a new path.
    On a fault, an operator must supply *new odometry* and then reauthorize.
    The caller must publish every step's velocity, including zeros.
    """

    def __init__(self, config: Config = None):
        self.config = config or Config()
        self.path: Tuple[Tuple[float, float], ...] = ()
        self.index = 0
        self.state = State.IDLE
        self.reason = 'awaiting path'
        self.authorized = False
        self.pose = None  # x [m], y [m], yaw [rad]
        self.last_odom_s = None
        self.odom_sequence = 0
        self._fault_odom_sequence = -1
        self.last_command = ZERO

    def _fault(self, reason: str):
        self.state = State.FAULT
        self.reason = reason
        self.authorized = False
        self.last_command = ZERO
        self._fault_odom_sequence = self.odom_sequence

    def set_path(self, waypoints: Iterable[Tuple[float, float]], frame: str = 'odom_frame') -> bool:
        """Replace path. Reject invalid input and stop immediately."""
        self.authorized = False
        self.last_command = ZERO
        self.path = ()
        self.index = 0
        if frame != 'odom_frame':
            self._fault('invalid path frame; expected odom_frame')
            return False
        try:
            points = tuple((float(x), float(y)) for x, y in waypoints)
        except (TypeError, ValueError, OverflowError):
            self._fault('invalid waypoint format')
            return False
        if not points or len(points) > self.config.max_waypoints:
            self._fault('path must contain 1 to %d points' % self.config.max_waypoints)
            return False
        if not all(isfinite(x) and isfinite(y) for x, y in points):
            self._fault('invalid/non-finite waypoint')
            return False
        self.path = points
        self.state = State.READY
        self.reason = 'valid path received; waiting for authorization'
        self._fault_odom_sequence = -1
        return True

    def update_odom(self, x: float, y: float, yaw_rad: float, now_s: float):
        if not all(isfinite(v) for v in (x, y, yaw_rad, now_s)):
            self._fault('invalid odometry')
            return
        if self.last_odom_s is not None and now_s < self.last_odom_s:
            self._fault('nonmonotonic odometry arrival time')
            return
        self.pose = (x, y, wrap_angle(yaw_rad))
        self.last_odom_s = now_s
        self.odom_sequence += 1

    def _fresh(self, now_s: float) -> bool:
        return (self.pose is not None and self.last_odom_s is not None
                and isfinite(now_s) and 0 <= now_s - self.last_odom_s
                <= self.config.odometry_timeout_s)

    def authorize(self, now_s: float) -> bool:
        if not self.path or self.state not in (State.READY, State.FAULT):
            self.reason = 'authorization rejected: no valid pending path'
            return False
        if not self._fresh(now_s):
            self.reason = 'authorization rejected: fresh odometry required'
            return False
        if self.state == State.FAULT and self.odom_sequence <= self._fault_odom_sequence:
            self.reason = 'authorization rejected: new odometry required after interruption'
            return False
        self.authorized = True
        self.state = State.ACTIVE
        self.reason = 'authorized for isolated simulation'
        return True

    def cancel(self):
        self.authorized = False
        self.state = State.CANCELLED
        self.reason = 'mission cancelled; new path required'
        self.last_command = ZERO
        self.path = ()
        self.index = 0

    def revoke_authorization(self):
        self._fault('authorization revoked')

    def step(self, now_s: float) -> Velocity:
        self.last_command = ZERO
        if self.state != State.ACTIVE or not self.authorized:
            return ZERO
        if not self._fresh(now_s):
            self._fault('stale/lost odometry')
            return ZERO
        if not self.path:
            self._fault('path lost')
            return ZERO

        x, y, yaw = self.pose
        # Several coincident waypoints can be consumed without moving.
        while self.index < len(self.path):
            tx, ty = self.path[self.index]
            if hypot(tx - x, ty - y) <= self.config.arrival_tolerance_m:
                self.index += 1
            else:
                break
        if self.index >= len(self.path):
            self.state = State.COMPLETED
            self.authorized = False
            self.reason = 'all waypoints reached; stopped'
            return ZERO

        tx, ty = self.path[self.index]
        dx, dy = tx - x, ty - y
        dist = hypot(dx, dy)
        heading = atan2(dy, dx)
        error = wrap_angle(heading - yaw)
        angular = clamp(self.config.angular_gain * error, self.config.max_angular_rps)
        if abs(error) > self.config.rotate_first_threshold_rad:
            self.last_command = Velocity(0.0, angular)
        else:
            # Slow near a target and while misaligned; never reverse.
            linear = min(self.config.max_linear_mps,
                         max(0.0, self.config.linear_gain * dist))
            linear *= max(0.0, cos(error))
            self.last_command = Velocity(linear, angular)
        return self.last_command

    def snapshot(self) -> dict:
        return {
            'state': self.state.value,
            'reason': self.reason,
            'authorized': self.authorized,
            'waypoint_index': self.index,
            'waypoint_count': len(self.path),
        }
