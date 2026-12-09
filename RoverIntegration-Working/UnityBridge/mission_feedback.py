"""Simulation-only Unity mission feedback with stable Unity-submitted mission IDs.

This file does not access ROS, publish motion, or authorize execution.  It
tracks one mission accepted by the isolated UnityBridge mission receiver.
"""

from __future__ import annotations

from copy import deepcopy

TERMINAL = frozenset(("completed", "failed", "cancelled"))


class MissionFeedback:
    def __init__(self):
        self._status = None

    def accept(self, mission_id, waypoint_count):
        if self._status and self._status["status"] not in TERMINAL:
            raise RuntimeError("A simulation mission is still pending")
        if not isinstance(mission_id, str) or not mission_id.strip():
            raise ValueError("Invalid submitted mission ID")
        if not isinstance(waypoint_count, int) or waypoint_count < 2:
            raise ValueError("Invalid submitted waypoint count")
        self._status = {
            "mission_id": mission_id,
            "source": "ros2_simulation",
            "status": "accepted",
            "state": "ACCEPTED",
            "waypoint_index": 0,
            "waypoint_count": waypoint_count,
            "progress_fraction": 0.0,
            "reason": None,
            "simulation_execution_requested": True,
            "physical_execution_enabled": False,
            # Legacy compatibility: no physical execution permission is issued.
            "execution_enabled": False,
        }

    def observe(self, raw_state, fresh=True):
        """Convert actual follower feedback to a Unity-facing mission snapshot.

        The ROS status message is NOT assumed to have an identifier; it is
        associated only with the single admitted mission by the receiver.
        """
        if self._status is None or self._status["status"] in TERMINAL:
            return False
        if not fresh or not isinstance(raw_state, dict):
            return False
        state = str(raw_state.get("state", "")).upper()
        if state not in ("READY", "ACTIVE", "COMPLETED", "FAULT", "CANCELLED"):
            return False
        if state == "COMPLETED":
            # The execution coroutine confirms completion before we emit a
            # terminal state.  A stale/leftover ROS status is not sufficient.
            return False
        if state in ("FAULT", "CANCELLED"):
            # The coroutine will report the terminal state with its reason.
            return False
        desired = "running" if state == "ACTIVE" else "starting"
        rank = {"accepted": 0, "starting": 1, "running": 2}
        changed = False
        if rank[desired] > rank.get(self._status["status"], -1):
            self._status["status"] = desired
            self._status["state"] = state
            changed = True
        total = self._status["waypoint_count"]
        index = raw_state.get("waypoint_index")
        # ROS follower waypoint_index is zero-based; do not infer completion.
        if type(index) is int and 0 <= index < total:
            if index > self._status["waypoint_index"]:
                self._status["waypoint_index"] = index
                self._status["progress_fraction"] = round(index / total, 4)
                changed = True
        return changed

    def complete(self):
        self._terminal("completed", None)

    def fail(self, reason):
        self._terminal("failed", reason)

    def cancel(self, reason):
        self._terminal("cancelled", reason)

    def _terminal(self, status, reason):
        if self._status is None or self._status["status"] in TERMINAL:
            return
        self._status["status"] = status
        self._status["state"] = status.upper()
        self._status["reason"] = None if reason is None else str(reason)[:512]
        if status == "completed":
            self._status["waypoint_index"] = self._status["waypoint_count"]
            self._status["progress_fraction"] = 1.0

    def snapshot(self):
        return deepcopy(self._status)

    def decorate_telemetry(self, payload):
        """Keep original stream metadata; overlay only mission if admitted."""
        mission = self.snapshot()
        if mission is None:
            return payload
        payload = dict(payload)
        # Preserve raw ROS follower status for debugging and schema review.
        payload["raw_mission_status"] = payload.get("mission")
        payload["mission"] = mission
        return payload


def usable_mission_id(message):
    """Echo ID on rejected requests only if it is a safe usable string."""
    if not isinstance(message, dict):
        return None
    mission_id = message.get("mission_id")
    if (isinstance(mission_id, str) and 0 < len(mission_id) <= 128
            and mission_id.strip()):
        return mission_id
    return None


def mission_progress_event(status):
    if status is None:
        return None
    return {
        "type": "mission_progress",
        "schema_version": "1.0",
        "mission_id": status["mission_id"],
        "status": status["status"],
        "state": status["state"],
        "waypoint_index": status["waypoint_index"],
        "waypoint_count": status["waypoint_count"],
        "progress_fraction": status["progress_fraction"],
        "reason": status["reason"],
        "physical_execution_enabled": False,
    }
