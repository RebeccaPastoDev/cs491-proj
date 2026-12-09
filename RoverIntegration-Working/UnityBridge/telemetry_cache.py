"""Read-only live telemetry normalization, freshness cache and JSON serialization.

No ROS 2 import is required: fixtures and Windows tests use the same parser.
No publisher, motion authorization or motor API is present in this module.
"""
from __future__ import annotations

import copy
import json
import math
import threading
import time
from datetime import datetime, timezone

STREAMS = ("battery", "odometry", "imu", "lidar", "mission", "control")
SENSOR_STREAMS = ("battery", "odometry", "imu", "lidar")
TOPIC_NAMES = {
    "battery": "/battery",
    "odometry": "/odom_raw",
    "imu": "/imu",
    "lidar": "/scan",
    "mission": "/mission/status",
    "control": "/control_state",
}
MAX_SCAN_SAMPLES = 8192
MAX_STATUS_BYTES = 32768


def utc_now():
    return datetime.now(timezone.utc).isoformat()


def finite(value, name):
    if type(value) not in (int, float) or not math.isfinite(value):
        raise ValueError("Invalid nonfinite/nonnumeric " + name)
    return float(value)


def vector3(vec, name):
    return {
        axis: finite(getattr(vec, axis), name + "." + axis)
        for axis in ("x", "y", "z")
    }


def quaternion(orientation):
    values = {
        axis: finite(getattr(orientation, axis), "orientation." + axis)
        for axis in ("x", "y", "z", "w")
    }
    norm = math.sqrt(sum(v*v for v in values.values()))
    if abs(norm - 1.0) > 0.05:
        raise ValueError("Odometry/IMU quaternion is not normalized")
    return values


def ros_stamp(message):
    """Preserve source time when a message has a ROS Header."""
    header = getattr(message, "header", None)
    stamp = getattr(header, "stamp", None)
    if stamp is None:
        return None
    sec = getattr(stamp, "sec", None)
    ns = getattr(stamp, "nanosec", None)
    if type(sec) is not int or type(ns) is not int or ns < 0 or ns >= 1000000000:
        raise ValueError("Invalid ROS header timestamp")
    return {"sec": sec, "nanosec": ns}


def valid_json_value(value, depth=0):
    """Reject NaN, Inf, unexpected types, and deeply nested status payloads."""
    if depth > 12:
        raise ValueError("Status JSON nesting is too deep")
    if value is None or type(value) in (bool, str, int):
        return
    if type(value) is float:
        finite(value, "status number")
        return
    if type(value) is list:
        if len(value) > 1024:
            raise ValueError("Status array too large")
        for element in value:
            valid_json_value(element, depth + 1)
        return
    if type(value) is dict:
        if len(value) > 256:
            raise ValueError("Too many status keys")
        for k, v in value.items():
            if type(k) is not str:
                raise ValueError("Non-string status key")
            valid_json_value(v, depth + 1)
        return
    raise ValueError("Unsupported status JSON value")


def parse_ros_payload(stream, msg):
    """Normalize actual ROS messages or ROS-shaped fixture objects."""
    if stream == "battery":
        raw = getattr(msg, "data", None)
        if type(raw) is not int or not 0 <= raw <= 65535:
            raise ValueError("Battery must be std_msgs/UInt16")
        return {"raw_value": raw, "voltage_v": raw / 10.0}, None

    if stream == "odometry":
        pose = msg.pose.pose
        twist = msg.twist.twist
        return {
            "timestamp": ros_stamp(msg),
            "frame_id": str(msg.header.frame_id),
            "child_frame_id": str(msg.child_frame_id),
            "position_m": vector3(pose.position, "position"),
            "orientation": quaternion(pose.orientation),
            "linear_velocity_m_s": vector3(twist.linear, "measured linear velocity"),
            "angular_velocity_rad_s": vector3(twist.angular, "measured angular velocity"),
        }, ros_stamp(msg)

    if stream == "imu":
        return {
            "timestamp": ros_stamp(msg),
            "frame_id": str(msg.header.frame_id),
            "orientation": quaternion(msg.orientation),
            "angular_velocity_rad_s": vector3(msg.angular_velocity, "imu angular velocity"),
            "linear_acceleration_m_s2": vector3(msg.linear_acceleration, "imu acceleration"),
        }, ros_stamp(msg)

    if stream == "lidar":
        a_min = finite(msg.angle_min, "scan angle_min")
        a_max = finite(msg.angle_max, "scan angle_max")
        a_inc = finite(msg.angle_increment, "scan angle_increment")
        r_min = finite(msg.range_min, "scan range_min")
        r_max = finite(msg.range_max, "scan range_max")
        if a_inc <= 0 or a_max < a_min or r_min < 0 or r_max <= r_min:
            raise ValueError("Invalid scan geometry/range limits")
        readings = msg.ranges
        if len(readings) > MAX_SCAN_SAMPLES:
            raise ValueError("LiDAR scan exceeds bounded sample count")
        sanitized = []
        for reading in readings:
            try:
                x = finite(reading, "LiDAR range")
            except ValueError:
                x = None
            sanitized.append(x if x is not None and r_min <= x <= r_max else None)
        return {
            "timestamp": ros_stamp(msg),
            "frame_id": str(msg.header.frame_id),
            "angle_min_rad": a_min,
            "angle_max_rad": a_max,
            "angle_increment_rad": a_inc,
            "range_min_m": r_min,
            "range_max_m": r_max,
            "ranges_m": sanitized,
        }, ros_stamp(msg)

    if stream in ("mission", "control"):
        raw = getattr(msg, "data", None)
        if type(raw) is not str or len(raw.encode("utf-8")) > MAX_STATUS_BYTES:
            raise ValueError("Status must be a bounded JSON string")
        try:
            decoded = json.loads(raw, parse_constant=lambda x: (_ for _ in ()).throw(
                ValueError("Nonfinite JSON constant: " + x)))
        except (TypeError, ValueError, json.JSONDecodeError) as exc:
            raise ValueError("Malformed " + stream + " status JSON") from exc
        if type(decoded) is not dict:
            raise ValueError("Status must be a JSON object")
        valid_json_value(decoded)
        if stream == "control" and decoded.get("physical_execution_enabled") is True:
            raise ValueError("Physical-execution control flag is disallowed")
        return decoded, None

    raise ValueError("Unsupported stream: " + str(stream))


class TelemetryCache:
    """Thread-safe latest-only cache. Stale data are represented by null."""

    def __init__(self, stale_seconds=3.0, source="synthetic",
                 clock=time.monotonic):
        stale_seconds = finite(stale_seconds, "stale_seconds")
        if stale_seconds <= 0:
            raise ValueError("stale_seconds must be positive")
        if source not in ("synthetic", "ros2_unverified", "recorded_physical_rover", "physical_rover"):
            raise ValueError("Use an honest configured source label")
        self._lock = threading.RLock()
        self._clock = clock
        self.stale_seconds = stale_seconds
        self.source = source
        self._records = {
            stream: {
                "data": None, "at": None, "source_timestamp": None,
                "received_at_utc": None, "invalid_samples": 0,
                "last_error": None,
            }
            for stream in STREAMS
        }

    def ingest(self, stream, message):
        if stream not in STREAMS:
            raise ValueError("Unsupported telemetry stream: " + str(stream))
        try:
            parsed, stamp = parse_ros_payload(stream, message)
            # Enforce strict JSON serialization before caching any incoming sample.
            json.dumps(parsed, allow_nan=False)
        except (ValueError, TypeError, OverflowError, AttributeError) as exc:
            with self._lock:
                entry = self._records[stream]
                entry["invalid_samples"] += 1
                entry["last_error"] = type(exc).__name__ + ": " + str(exc)[:180]
            return False
        with self._lock:
            entry = self._records[stream]
            entry["data"] = copy.deepcopy(parsed)
            entry["at"] = self._clock()
            entry["source_timestamp"] = stamp
            entry["received_at_utc"] = utc_now()
            entry["last_error"] = None
        return True

    def snapshot(self):
        now = self._clock()
        with self._lock:
            records = copy.deepcopy(self._records)
        statuses = {}
        data = {}
        for stream, entry in records.items():
            age = None if entry["at"] is None else max(0.0, now - entry["at"])
            status = ("never_received" if entry["at"] is None else
                      "fresh" if age <= self.stale_seconds else "stale")
            data[stream] = entry["data"] if status == "fresh" else None
            statuses[stream] = {
                "topic": TOPIC_NAMES[stream],
                "status": status,
                "age_seconds": round(age, 4) if age is not None else None,
                "received_at_utc": entry["received_at_utc"],
                "source_timestamp": entry["source_timestamp"],
                "invalid_samples": entry["invalid_samples"],
                "last_error": entry["last_error"],
            }
        return data, statuses

    def telemetry(self):
        data, streams = self.snapshot()
        fresh_sensor_data = any(streams[x]["status"] == "fresh"
                                for x in SENSOR_STREAMS)
        packet = {
            "type": "telemetry",
            "schema_version": "1.0",
            # Historical playback must remain distinct from live telemetry.
            "telemetry_mode": "recorded" if self.source == "recorded_physical_rover" else "live",
            "source": self.source,
            "sensor_source": self.source,
            "rover_id": "rover_01",
            "timestamp_utc": utc_now(),
            # Means currently receiving *fresh dynamically ingested samples*,
            # NOT a claim that the source is physical hardware.
            "is_live": fresh_sensor_data and self.source != "recorded_physical_rover",
            "physical_execution_enabled": False,
            "battery": data["battery"],
            "odometry": data["odometry"],
            "imu": data["imu"],
            "lidar": data["lidar"],
            "mission": data["mission"],
            "control": data["control"],
            "streams": streams,
        }
        json.dumps(packet, allow_nan=False)
        return packet
