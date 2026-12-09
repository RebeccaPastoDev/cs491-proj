"""Isolated-simulation WebSocket mission receiver with stable mission feedback.

Only a *validated* Unity mission is admitted to the existing ROS simulation
adapter.  This module never publishes /cmd_vel or enables physical hardware.
"""

import asyncio
import json
import time

from unity_bridge import prepare_mission, utc_timestamp
from mission_feedback import (mission_progress_event, usable_mission_id)


def _json(data):
    return json.dumps(data, allow_nan=False)


def _is_cancelled(error):
    message = str(error).lower()
    return any(term in message for term in (
        "cancel", "interrupted by operator", "manual takeover",
        "authorization lost", "stop_latched"))


async def _emit(websocket, feedback):
    status = feedback.snapshot()
    await websocket.send(_json(mission_progress_event(status)))


async def _execute_and_report(websocket, adapter, feedback, mission_id, points):
    """Observe actual ROS follower status while keeping network responsive."""
    submitted_at = time.monotonic()
    execution = asyncio.create_task(adapter.execute_mission(mission_id, points))
    try:
        while not execution.done():
            # Only current, fresh ROS feedback can advance progress.  We do
            # not fabricate motion from a successful mission acknowledgment.
            status = getattr(adapter, "mission", None)
            fresh_fn = getattr(adapter, "feedback_fresh", None)
            fresh = bool(fresh_fn()) if callable(fresh_fn) else False
            # Discard feedback cached before this specific mission started.
            receipt = getattr(adapter, "mission_received", None)
            if receipt is not None:
                fresh = fresh and receipt > submitted_at
            if feedback.observe(status, fresh=fresh):
                await _emit(websocket, feedback)
            await asyncio.wait([execution], timeout=0.1)

        # Propagate all errors to the terminal status reporter.
        await execution
        feedback.complete()
        await _emit(websocket, feedback)
        print("Simulation mission finished:", mission_id, flush=True)
    except asyncio.CancelledError:
        execution.cancel()
        await asyncio.gather(execution, return_exceptions=True)
        feedback.cancel("WebSocket session interrupted")
        # Sending can fail if the socket has closed; telemetry will also have
        # the terminal snapshot in the server cache until next mission.
        raise
    except Exception as exc:
        if _is_cancelled(exc):
            feedback.cancel(str(exc))
        else:
            feedback.fail(str(exc))
        print("Simulation mission failed:", mission_id, exc, flush=True)
        await _emit(websocket, feedback)


async def receive_simulation_messages(websocket, adapter, scale, feedback):
    """Retain existing ACK fields, adding explicit *simulation* intent.

    A mission ACK means validated/admitted, NOT movement.  Progress events
    carry the same submitted ID through completion, failure or cancellation.
    """
    async for raw_message in websocket:
        message = None
        try:
            message = json.loads(raw_message)
            mission = prepare_mission(message, scale)
            mission_id = mission["mission_id"]

            if (adapter.active_mission_id is not None
                    or getattr(adapter, "admission_pending", False)):
                raise ValueError("Another mission is already running")
            if mission_id in adapter.seen_mission_ids:
                raise ValueError("Duplicate mission ID")
            if not adapter.ready_for_mission():
                raise ValueError("Simulation is not ready")

            points = [(p["x"], p["y"])
                      for p in mission["ros_waypoints_m"]]

            # Keep legacy execution_enabled=False to mean physical execution
            # is disabled; do not advertise a validated route as moving.
            mission = dict(mission)
            mission["simulation_execution_requested"] = True
            mission["simulation_status"] = "accepted"
            response = {
                "type": "mission_ack", "schema_version": "1.0",
                "timestamp_utc": utc_timestamp(), "accepted": True,
                "physical_execution_enabled": False,
                "simulation_execution_requested": True,
                "mission": mission,
            }
            encoded = _json(response)
        except (ValueError, TypeError, OverflowError, KeyError) as exc:
            response = {
                "type": "mission_ack", "schema_version": "1.0",
                "timestamp_utc": utc_timestamp(), "accepted": False,
                "error": str(exc), "physical_execution_enabled": False,
            }
            submitted_id = usable_mission_id(message)
            if submitted_id is not None:
                response["mission_id"] = submitted_id
            await websocket.send(_json(response))
            continue

        # Reserve admission prior to first await to prevent concurrent
        # WebSocket clients claiming the same single-active ROS follower.
        feedback.accept(mission_id, len(points))
        adapter.admission_pending = True
        try:
            await websocket.send(encoded)
            await _emit(websocket, feedback)
            await _execute_and_report(
                websocket, adapter, feedback, mission_id, points)
        except asyncio.CancelledError:
            feedback.cancel("Client session cancelled")
            raise
        except Exception as exc:
            # A disconnect before execution also needs a terminal record.
            feedback.fail("WebSocket transport failed: " + str(exc))
            raise
        finally:
            adapter.admission_pending = False
