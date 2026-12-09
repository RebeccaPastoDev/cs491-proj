"""Additive UnityBridge recorded/live telemetry server (Python 3.10+, ROS optional).

Place next to Rebecca's unchanged unity_bridge.py and mission_validator.py.
Recorded mode delegates to the ORIGINAL server's receiver and serializer.
Live mode uses a read-only ROS subscriber/cache or labeled synthetic source.
No motor output, control services, authorization, or physical execution.
"""
import argparse
import asyncio
import json
import math
from coordinate_converter import DEFAULT_SCALE

from websockets.legacy.server import serve

import unity_bridge as upstream
from telemetry_cache import TelemetryCache
from synthetic_source import feed_synthetic
from mission_feedback import MissionFeedback

CADENCE_SECONDS = .1


async def stream_live(websocket, cache, mission_feedback=None):
    while True:
        payload = cache.telemetry()
        if mission_feedback is not None:
            payload = mission_feedback.decorate_telemetry(payload)
        await websocket.send(json.dumps(payload, allow_nan=False))
        await asyncio.sleep(CADENCE_SECONDS)


async def handle_live_client(websocket, cache, scale,
                             mission_adapter=None, mission_feedback=None,
                             manual_adapter=None):
    # Preserve Rebecca's original mission validation and mission_ack behavior.
    state = {"mission_id": None, "status": "idle"}
    if mission_adapter is not None:
        from simulation_receiver import receive_simulation_messages
        receiver = receive_simulation_messages(
            websocket, mission_adapter, scale, mission_feedback)
    elif manual_adapter is not None:
        from manual_message_router import receive_manual_messages
        receiver = receive_manual_messages(
            websocket, state, scale, manual_adapter)
    else:
        receiver = upstream.receive_messages(websocket, state, scale)

    tasks = [
        asyncio.create_task(stream_live(websocket, cache, mission_feedback)),
        asyncio.create_task(receiver),
        asyncio.create_task(websocket.wait_closed()),
    ]
    try:
        done, pending = await asyncio.wait(
            tasks, return_when=asyncio.FIRST_COMPLETED)
        # Propagate server failures instead of silently stopping streaming.
        for task in done:
            if not task.cancelled():
                exc = task.exception()
                if exc is not None:
                    from websockets.exceptions import ConnectionClosed
                    if not isinstance(exc, ConnectionClosed):
                        raise exc
    finally:
        for task in tasks:
            task.cancel()
        await asyncio.gather(*tasks, return_exceptions=True)


async def serve_bridge(args):
    recorded = upstream.load_recorded_telemetry() if args.mode == "recorded" else None
    cache = None
    ros_adapter = None
    synthetic_task = None
    playback_task = None
    mission_adapter = None
    mission_spin_task = None
    mission_feedback = None
    manual_adapter = None
    manual_node = None
    manual_executor = None
    manual_spin_task = None
    manual_client_active = False

    if args.mode == "live":
        source = "synthetic" if args.source == "synthetic" else "ros2_unverified"
        import os
        if (args.source == "ros"
                and os.environ.get("ROS_DOMAIN_ID") == "20"
                and os.environ.get("ROS_LOCALHOST_ONLY") == "0"):
            source = "physical_rover"
        cache = TelemetryCache(
            stale_seconds=args.stale_seconds, source=source)

        if args.source == "ros":
            # Import ROS only in the explicit ROS mode. Never connect to
            # external or physical topics from the Windows offline demo.
            from ros_telemetry_adapter import ReadOnlyRosAdapter
            ros_adapter = ReadOnlyRosAdapter(cache)
            ros_adapter.start()
        else:
            synthetic_task = asyncio.create_task(feed_synthetic(
                cache, drop_topic=args.synthetic_drop_topic))

    if args.mode == "playback":
        from recorded_source import feed_recorded
        cache = TelemetryCache(
            stale_seconds=args.stale_seconds,
            source="recorded_physical_rover")

    async def spin_mission_adapter(executor):
        # Keep mission callbacks and admission on the same asyncio thread.
        while True:
            executor.spin_once(timeout_sec=0)
            await asyncio.sleep(0.01)

    async def handler(websocket, path):
        nonlocal manual_client_active
        if manual_adapter is not None:
            if manual_client_active:
                await websocket.close(code=1013, reason='Control client already connected')
                return
            manual_client_active = True
        if args.mode == "recorded":
            # Exact existing path from upstream. Does not alter the ACK or
            # recording bytes, and remains the default run mode.
            await upstream.handle_client(websocket, recorded, args.scale)
        else:
            try:
                await handle_live_client(
                    websocket, cache, args.scale,
                    mission_adapter, mission_feedback, manual_adapter)
            finally:
                manual_client_active = False

    try:
        import os
        if (args.mode == 'live' and args.source == 'ros'
                and not args.enable_sim_missions
                and os.environ.get('ROS_DOMAIN_ID') == '20'
                and os.environ.get('ROS_LOCALHOST_ONLY') == '0'):
            from rclpy.node import Node
            from rclpy.executors import SingleThreadedExecutor
            from manual_control_adapter import ManualControlAdapter
            manual_node = Node('unity_manual_control', context=ros_adapter.context)
            manual_adapter = ManualControlAdapter(manual_node)
            manual_executor = SingleThreadedExecutor(context=ros_adapter.context)
            manual_executor.add_node(manual_node)
            manual_spin_task = asyncio.create_task(
                spin_mission_adapter(manual_executor))
            print('Manual control adapter: ENABLED (test integration)')

        if args.enable_sim_missions:
            from ros_mission_adapter import RosMissionAdapter

            mission_adapter = RosMissionAdapter(
                context=ros_adapter.context)
            mission_adapter.admission_pending = False
            mission_feedback = MissionFeedback()

            # Reuse the ROS context but maintain a separate executor.
            from rclpy.executors import SingleThreadedExecutor
            mission_executor = SingleThreadedExecutor(
                context=ros_adapter.context)
            mission_executor.add_node(mission_adapter)

            mission_spin_task = asyncio.create_task(
                spin_mission_adapter(mission_executor))

            print("Simulation mission execution: ENABLED")

        async with serve(handler, args.host, args.port,
                         max_size=256*1024, ping_interval=20, ping_timeout=20):
            print("ARPS UNITYBRIDGE TELEMETRY EXTENSION")
            print("Mode:", args.mode)
            print("Endpoint: ws://%s:%d" % (args.host, args.port))
            print("Physical execution: DISABLED")
            if args.mode == "live":
                print("Data source:", args.source,
                      "(synthetic != physical rover)" if args.source == "synthetic" else
                      "(ROS domain 77 isolated; hardware unverified)")
                print("Freshness threshold:", args.stale_seconds, "s")
            elif args.mode == "playback":
                print("Data source: historical physical rover recording (not live)")
            else:
                print("Data source: existing recorded telemetry (not live)")
            if args.mode == "playback":
                print("Playback archive:", args.archive)
                print("Playback speed:", args.playback_speed)
                playback_task = asyncio.create_task(
                    feed_recorded(cache, args.archive, args.playback_speed))
                # Surface playback failures instead of silently streaming empty data.
                await playback_task
                print("Playback finished; restart server to replay.")
            await asyncio.Future()
    finally:
        if playback_task is not None:
            playback_task.cancel()
            await asyncio.gather(playback_task, return_exceptions=True)
        if synthetic_task is not None:
            synthetic_task.cancel()
            await asyncio.gather(synthetic_task, return_exceptions=True)
        if mission_spin_task is not None:
            mission_spin_task.cancel()
            await asyncio.gather(
                mission_spin_task, return_exceptions=True)
            mission_executor.shutdown()

        if mission_adapter is not None:
            mission_adapter.destroy_node()

        if manual_adapter is not None:
            manual_adapter.disconnect()
        if manual_spin_task is not None:
            manual_spin_task.cancel()
            await asyncio.gather(manual_spin_task, return_exceptions=True)
        if manual_executor is not None:
            manual_executor.shutdown()
        if manual_node is not None:
            manual_node.destroy_node()
        if ros_adapter is not None:
            ros_adapter.stop()


def parse_args(argv=None):
    parser = argparse.ArgumentParser(
        description="Read-only recorded/live UnityBridge telemetry extension")
    parser.add_argument("--mode", choices=("recorded", "live", "playback"),
                        default="recorded",
                        help="Recorded is the safe default, preserving existing behavior.")
    parser.add_argument("--source", choices=("synthetic", "ros"),
                        default="synthetic",
                        help="Live mode source; ROS mode requires isolated ROS 2 Humble.")
    parser.add_argument(
        "--enable-sim-missions", action="store_true",
        help="Enable autonomous missions in isolated ROS simulation only.")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--scale", type=float, default=DEFAULT_SCALE)
    parser.add_argument("--stale-seconds", type=float, default=3.0)
    parser.add_argument("--synthetic-drop-topic",
                        choices=("battery","odometry","imu","lidar","mission","control"),
                        default=None,
                        help="Optional synthetic dropout for freshness testing.")
    from pathlib import Path
    default_archive = (
        Path(__file__).resolve().parent.parent
        / "RoverTelemetry" / "manual_drive_01.tar.gz"
    )
    parser.add_argument("--archive", default=str(default_archive))
    parser.add_argument("--playback-speed", type=float, default=1.0)
    args = parser.parse_args(argv)

    if args.enable_sim_missions and (
            args.mode != "live" or args.source != "ros"):
        parser.error("Simulation missions require --mode live --source ros")

    if not math.isfinite(args.playback_speed) or args.playback_speed <= 0:
        parser.error("Playback speed must be finite and positive")
    if args.mode == "playback" and not Path(args.archive).is_file():
        parser.error("Playback archive not found: " + args.archive)
    if args.host not in ("127.0.0.1", "localhost"):
        parser.error("Local-only endpoint required; do not expose unauthenticated server")
    if not 0 < args.port <= 65535:
        parser.error("Invalid port")
    if not math.isfinite(args.scale) or args.scale <= 0:
        parser.error("Invalid scale")
    if not math.isfinite(args.stale_seconds) or args.stale_seconds <= 0:
        parser.error("stale-seconds must be finite and positive")
    return args


if __name__ == "__main__":
    try:
        asyncio.run(serve_bridge(parse_args()))
    except KeyboardInterrupt:
        print("\nBridge extension stopped.")
