"""Strict, ROS-independent safety gate for control-state feedback.

A mission may request movement only while explicit local authorization AND
fresh, validated control arbiter state == 'auto' are present. This module
never grants permission on its own and never communicates with hardware.
"""
import json
import math
from dataclasses import dataclass


@dataclass(frozen=True)
class GateResult:
    allowed: bool
    reason: str


class ArbiterGate:
    def __init__(self, timeout_s=0.30):
        if not math.isfinite(timeout_s) or timeout_s <= 0:
            raise ValueError('timeout_s must be positive and finite')
        self.timeout_s = timeout_s
        self.last_state_at = None
        self.state = None
        self.reason = 'no_control_state'

    def update(self, json_text, now_s):
        """Parse the arbiter's actual std_msgs/String JSON schema.

        Invalid/malformed/missing fields explicitly invalidate previous state.
        """
        self.last_state_at = None
        self.state = None
        self.reason = 'invalid_control_state'
        try:
            obj = json.loads(json_text)
            if not isinstance(obj, dict):
                return False
            if obj.get('state') not in ('idle', 'auto', 'manual', 'stop_latched'):
                return False
            if obj.get('physical_execution_enabled') is not False:
                return False
            if type(obj.get('odometry_fresh')) is not bool:
                return False
            if not math.isfinite(now_s):
                return False
            self.state = obj['state']
            self.last_state_at = now_s
            self.reason = str(obj.get('reason', 'unspecified'))[:128]
            self.odometry_fresh = obj['odometry_fresh']
            return True
        except (TypeError, ValueError, json.JSONDecodeError, OverflowError):
            return False

    def check(self, now_s):
        if self.last_state_at is None or self.state is None:
            return GateResult(False, 'control_state_missing_or_invalid')
        if not math.isfinite(now_s) or not 0 <= now_s - self.last_state_at <= self.timeout_s:
            return GateResult(False, 'control_state_timeout')
        if self.state != 'auto':
            return GateResult(False, 'arbiter_not_auto:' + self.state)
        if not self.odometry_fresh:
            return GateResult(False, 'arbiter_odometry_stale')
        return GateResult(True, 'arbiter_auto_fresh')
