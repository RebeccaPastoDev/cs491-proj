"""UnityBridge -> Path Follower offline adapter.

This is NOT a ROS 2 node, Qt controller, or physical rover driver.
It only exchanges validation/test messages over a localhost WebSocket and
calculates velocities for a *local mathematical simulator*. It never publishes
ROS topics or sends a velocity command to a bridge or physical device.

Protocol grounded in RebeccaPastoDev/cs491-proj's unity-bridge/UnityBridge,
verified against README.md, mission_validator.py, coordinate_converter.py,
mock_unity_client.py and unity_bridge.py (Nov 2026).
"""

import argparse
import asyncio
import json
import math
from pathlib import Path
from urllib.parse import urlsplit

from arps_path_follower.controller import PathFollower, State, ZERO

# Explicitly provisional; MUST NOT be assumed valid for a physical rover.
DEFAULT_SCALE = 0.03048  # ROS meters per Unity world unit
DEFAULT_URI = "ws://127.0.0.1:8765"
MAX_MESSAGES = 500
MAX_WAYPOINTS = 1000


class IntegrationError(Exception):
    """Bridge-protocol or offline-simulation validation failure."""


def require_local_uri(uri):
    """Do not allow this demo to contact networks or a real rover."""
    parsed = urlsplit(uri)
    if parsed.scheme != "ws" or parsed.hostname not in ("localhost", "127.0.0.1"):
        raise IntegrationError("Only ws://127.0.0.1 or ws://localhost is allowed")
    if parsed.username or parsed.password or parsed.path not in ("", "/"):
        raise IntegrationError("Use a simple local WebSocket endpoint")
    if not parsed.port or not (0 < parsed.port < 65536):
        raise IntegrationError("Specify a valid WebSocket port")
    return uri


def finite_number(value, label):
    if type(value) not in (int, float) or not math.isfinite(value):
        raise IntegrationError("Invalid non-finite or nonnumeric " + label)
    return float(value)


def load_mission(path):
    with Path(path).open("r", encoding="utf-8") as stream:
        mission = json.load(stream)
    if not isinstance(mission, dict):
        raise IntegrationError("Mission must be a JSON object")
    required = {"type": "mission_start", "schema_version": "1.0",
                "mission_name": "fetch_water", "coordinate_frame": "unity_world"}
    if any(mission.get(key) != value for key, value in required.items()):
        raise IntegrationError("Mission violates the current Fetch Water protocol")
    mid = mission.get("mission_id")
    if not isinstance(mid, str) or not mid.strip() or len(mid) > 128:
        raise IntegrationError("Invalid mission_id")
    w = mission.get("waypoints")
    if not isinstance(w, list) or not 2 <= len(w) <= MAX_WAYPOINTS:
        raise IntegrationError("Mission must contain 2..1000 waypoints")
    for i, p in enumerate(w):
        if not isinstance(p, dict):
            raise IntegrationError("Invalid waypoint %d" % i)
        finite_number(p.get("x"), "Unity X at waypoint %d" % i)
        finite_number(p.get("z"), "Unity Z at waypoint %d" % i)
    return mission


def validate_recorded_telemetry(message):
    """Only verify the source; NEVER feed this stale recording into the follower."""
    if (message.get("type") != "telemetry" or
            message.get("source") != "recorded" or
            message.get("is_live") is not False or
            message.get("physical_execution_enabled") is not False):
        raise IntegrationError("Expected strictly recorded, non-actuating telemetry")
    required = ("battery", "odometry", "imu", "lidar")
    if any(not isinstance(message.get(n), dict) for n in required):
        raise IntegrationError("Recorded telemetry missing sensor data")
    return True


def parse_ack(message, original_mission, expected_scale=DEFAULT_SCALE):
    """Check ACK identity, authorization restrictions, units and conversion."""
    if message.get("type") != "mission_ack" or message.get("accepted") is not True:
        raise IntegrationError("Bridge rejected mission: %s" % message.get("error", "unknown"))
    if message.get("physical_execution_enabled") is not False:
        raise IntegrationError("Unsafe bridge response: physical execution not disabled")
    mission = message.get("mission")
    if not isinstance(mission, dict):
        raise IntegrationError("Missing converted mission")
    if (mission.get("mission_id") != original_mission["mission_id"] or
            mission.get("mission_name") != "fetch_water" or
            mission.get("status") != "validated" or
            mission.get("execution_enabled") is not False):
        raise IntegrationError("Unexpected ACK mission/status or unsafe execution flag")
    scale = finite_number(mission.get("scale"), "scale")
    if scale <= 0 or not math.isclose(scale, expected_scale, rel_tol=1e-9, abs_tol=1e-12):
        raise IntegrationError("Bridge conversion scale differs from expected; do not proceed")
    ros_points = mission.get("ros_waypoints_m")
    original = original_mission["waypoints"]
    if not isinstance(ros_points, list) or len(ros_points) != len(original):
        raise IntegrationError("Bridge returned wrong number of waypoints")
    converted = []
    for i, (src, dest) in enumerate(zip(original, ros_points)):
        if not isinstance(dest, dict):
            raise IntegrationError("Invalid converted waypoint %d" % i)
        x = finite_number(dest.get("x"), "ROS x")
        y = finite_number(dest.get("y"), "ROS y")
        expect_x, expect_y = src["z"] * scale, -src["x"] * scale
        if (not math.isclose(x, expect_x, rel_tol=1e-8, abs_tol=1e-8) or
                not math.isclose(y, expect_y, rel_tol=1e-8, abs_tol=1e-8)):
            raise IntegrationError("Coordinate conversion mismatch at waypoint %d" % i)
        converted.append((x, y))
    return converted


async def receive_message_of_type(ws, expected, timeout):
    """Bridge streams telemetry while the client waits for mission_ack."""
    for _ in range(MAX_MESSAGES):
        raw = await asyncio.wait_for(ws.recv(), timeout=timeout)
        msg = json.loads(raw)
        if not isinstance(msg, dict):
            raise IntegrationError("Bridge returned a non-object JSON message")
        if msg.get("type") == expected:
            return msg
        if msg.get("type") == "telemetry":
            validate_recorded_telemetry(msg)
        else:
            raise IntegrationError("Unexpected message type: %r" % msg.get("type"))
    raise IntegrationError("Too many messages without %s" % expected)


async def request_validated_path(uri, mission, timeout=10.0):
    """Real WebSocket handshake against the running *local* UnityBridge."""
    require_local_uri(uri)
    # Lazy import keeps the offline algorithm tests runnable without dependencies.
    try:
        import websockets
    except ImportError as exc:
        raise IntegrationError("Install websockets (13.1 supported) before WebSocket test") from exc
    print("Connecting to local UnityBridge:", uri)
    async with websockets.connect(uri, max_size=1024 * 1024) as ws:
        telemetry = await receive_message_of_type(ws, "telemetry", timeout)
        validate_recorded_telemetry(telemetry)
        print("PASS: recorded rover telemetry received; NOT used as live odometry")
        await ws.send(json.dumps(mission, allow_nan=False))
        ack = await receive_message_of_type(ws, "mission_ack", timeout)
        points = parse_ack(ack, mission)
        print("PASS: received validated mission_ack and %d converted ROS waypoints" % len(points))
        print("PASS: bridge says physical execution disabled")
        return points


def simulate_local_path(points, dt=0.05, max_time=180.0):
    """Explicitly authorizes a software-only math simulator. No ROS output."""
    if not points:
        raise IntegrationError("No path supplied")
    follower = PathFollower()
    if not follower.set_path(points, frame="odom_frame"):
        raise IntegrationError("Follower rejected path: " + follower.reason)
    x, y = points[0]
    yaw = 0.0
    now = 0.0
    follower.update_odom(x, y, yaw, now)
    if not follower.authorize(now):
        raise IntegrationError("Simulation authorization failed: " + follower.reason)
    print("LOCAL SIMULATION ONLY (explicitly requested; no robot hardware)")
    last_waypoint = -1
    nsteps = int(max_time / dt)
    for _ in range(nsteps):
        follower.update_odom(x, y, yaw, now)  # synthetic, fresh odometry
        cmd = follower.step(now)
        if abs(cmd.linear_mps) > 0.10 + 1e-10 or abs(cmd.angular_rps) > 0.30 + 1e-10:
            raise IntegrationError("Velocity exceeded provisional simulation limit")
        if follower.index != last_waypoint:
            print(" t=%5.1f s | waypoint %d/%d | pose (%.4f, %.4f) m" %
                  (now, follower.index, len(points), x, y))
            last_waypoint = follower.index
        if follower.state == State.COMPLETED:
            if cmd != ZERO or follower.authorized:
                raise IntegrationError("Completed mission did not stop")
            print("PASS: all converted waypoints reached in simulation")
            print("PASS: terminal linear/angular velocity = 0 / 0")
            print("Final simulated pose: (%.4f, %.4f) m" % (x, y))
            return {"state": follower.state.value, "pose": (x, y),
                    "time_s": now, "last_command": cmd,
                    "waypoint_count": len(points)}
        if follower.state == State.FAULT:
            raise IntegrationError("Follower fault: " + follower.reason)
        # *Only* locally integrate a mathematical model, no physical output.
        yaw += cmd.angular_rps * dt
        x += cmd.linear_mps * math.cos(yaw) * dt
        y += cmd.linear_mps * math.sin(yaw) * dt
        now += dt
    raise IntegrationError("Local simulation timed out at %.1f seconds" % now)


def main(argv=None):
    parser = argparse.ArgumentParser(description="UnityBridge -> PathFollower OFFLINE ONLY")
    parser.add_argument("--uri", default=DEFAULT_URI,
                        help="Localhost WebSocket endpoint only")
    parser.add_argument("--mission", default=str(Path(__file__).parent / "sample_mission.json"))
    parser.add_argument("--timeout", type=float, default=10.0)
    parser.add_argument("--simulate", action="store_true",
                        help="Explicitly enable only a mathematical waypoint simulation")
    args = parser.parse_args(argv)
    try:
        if not math.isfinite(args.timeout) or args.timeout <= 0:
            raise IntegrationError("Timeout must be a positive finite number")
        mission = load_mission(args.mission)
        points = asyncio.run(request_validated_path(args.uri, mission, args.timeout))
        if args.simulate:
            result = simulate_local_path(points)
            print("\nEND-TO-END OFFLINE BRIDGE + PATH FOLLOWER TEST PASSED")
            return result
        print("\nPATH VALIDATED; simulation not started (add --simulate to request it)")
        return {"validated": True, "waypoint_count": len(points)}
    except (OSError, ValueError, json.JSONDecodeError, IntegrationError,
            asyncio.TimeoutError, ImportError) as exc:
        print("INTEGRATION TEST FAILED:", str(exc))
        return None


if __name__ == "__main__":
    raise SystemExit(0 if main() is not None else 1)
