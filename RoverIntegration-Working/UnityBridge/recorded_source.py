"""Timed playback of historical rover sensor data without ROS 2."""

import asyncio
import json
import math
import tarfile
from types import SimpleNamespace

# Explicit sensor allowlist: never replay commands or control authorization.
SENSOR_TOPICS = {
    "/battery": "battery",
    "/odom_raw": "odometry",
    "/imu": "imu",
    "/scan": "lidar",
}

RECORDING_MEMBER = "manual_drive_01/manual_drive_01.jsonl"


def to_ros_object(value):
    """Convert recorded dictionaries into ROS-shaped Python objects."""
    if isinstance(value, dict):
        return SimpleNamespace(**{
            key: to_ros_object(item)
            for key, item in value.items()
        })
    if isinstance(value, list):
        return [to_ros_object(item) for item in value]
    return value


async def feed_recorded(cache, archive_path, speed=1.0):
    """Replay permitted sensor samples using original relative timing."""
    if not math.isfinite(speed) or speed <= 0:
        raise ValueError("Playback speed must be positive and finite")

    if cache.source != "recorded_physical_rover":
        raise ValueError("Playback requires a historical telemetry cache")

    loop = asyncio.get_running_loop()
    accepted = 0
    rejected = 0

    with tarfile.open(archive_path, "r:gz") as archive:
        recording = archive.extractfile(RECORDING_MEMBER)
        if recording is None:
            raise ValueError("Recording JSONL not found")

        with recording:
            start = loop.time()
            previous_elapsed = 0.0

            for line in recording:
                entry = json.loads(line)
                stream = SENSOR_TOPICS.get(entry["topic"])

                if stream is None:
                    continue

                elapsed = float(entry["elapsed_s"])
                if not math.isfinite(elapsed) or elapsed < previous_elapsed:
                    raise ValueError("Invalid recording timeline")

                previous_elapsed = elapsed

                # Absolute scheduling avoids accumulating playback delays.
                delay = start + elapsed / speed - loop.time()
                await asyncio.sleep(max(0.0, delay))

                message = to_ros_object(entry["data"])

                if cache.ingest(stream, message):
                    accepted += 1
                else:
                    rejected += 1

    print(f"Playback completed: {accepted} accepted, {rejected} rejected")
