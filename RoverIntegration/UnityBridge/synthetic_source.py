"""Deterministic ROS-shaped synthetic samples for offline protocol testing."""
import asyncio
import json
import math
from datetime import datetime, timezone
from types import SimpleNamespace as NS


def vec(x=0.0, y=0.0, z=0.0):
    return NS(x=x, y=y, z=z)


def quat():
    return NS(x=0., y=0., z=0., w=1.)


def header(frame):
    # Source time is generated at the point of creating this synthetic sample.
    now = datetime.now(timezone.utc).timestamp()
    sec = int(now)
    return NS(frame_id=frame, stamp=NS(sec=sec, nanosec=int((now-sec)*1e9)))


def generate_samples(step):
    """Return all six topic-shaped messages, with measured speed != approved speed."""
    odom = NS(
        header=header("odom_frame"), child_frame_id="base_footprint",
        pose=NS(pose=NS(position=vec(0.012*step, 0.0, 0.0), orientation=quat())),
        twist=NS(twist=NS(linear=vec(.04, 0., 0.),
                          angular=vec(0., 0., 0.015))),
    )
    imu = NS(header=header("imu_frame"), orientation=quat(),
             linear_acceleration=vec(0., 0., 9.81),
             angular_velocity=vec(0., 0., 0.015))
    laser = NS(header=header("laser_frame"), angle_min=-math.pi,
               angle_max=math.pi, angle_increment=math.pi / 180.,
               range_min=.12, range_max=8.,
               ranges=[1.2, float('nan'), float('inf'), 8.1, .8])
    battery = NS(data=78)
    mission = NS(data=json.dumps({
        "mission_id": "fetch_water_mock", "state": "ACTIVE",
        "waypoint_index": step % 4, "source": "synthetic"
    }))
    control = NS(data=json.dumps({
        "state": "auto", "approved_velocity_m_s": .08,
        "physical_execution_enabled": False, "source": "synthetic"
    }))
    return {
        "battery": battery, "odometry": odom, "imu": imu,
        "lidar": laser, "mission": mission, "control": control
    }


async def feed_synthetic(cache, interval=.2, drop_topic=None):
    """Only one bounded source task is started per server, not per client."""
    step = 0
    while True:
        for stream, sample in generate_samples(step).items():
            if stream != drop_topic:
                cache.ingest(stream, sample)
        step += 1
        await asyncio.sleep(interval)
