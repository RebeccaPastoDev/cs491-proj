"""WebSocket mission receiver for explicitly enabled ROS simulation."""

import asyncio
import json

from unity_bridge import prepare_mission, utc_timestamp


async def receive_simulation_messages(websocket, adapter, scale):
    async for raw_message in websocket:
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

            # Reuse the canonical coordinate conversion.
            points = [
                (point["x"], point["y"])
                for point in mission["ros_waypoints_m"]
            ]

            response = {
                "type": "mission_ack",
                "schema_version": "1.0",
                "timestamp_utc": utc_timestamp(),
                "accepted": True,
                "physical_execution_enabled": False,
                "mission": mission
            }

            encoded = json.dumps(response, allow_nan=False)

        except (ValueError, TypeError, OverflowError, KeyError) as error:
            await websocket.send(json.dumps({
                "type": "mission_ack",
                "schema_version": "1.0",
                "timestamp_utc": utc_timestamp(),
                "accepted": False,
                "error": str(error),
                "physical_execution_enabled": False
            }, allow_nan=False))
            continue

        # Reserve admission before yielding to another WebSocket client.
        adapter.admission_pending = True

        try:
            await websocket.send(encoded)
            await adapter.execute_mission(mission_id, points)
        except asyncio.CancelledError:
            raise
        except Exception as error:
            print("Simulation mission failed:", mission_id, error,
                  flush=True)
        else:
            print("Simulation mission finished:", mission_id,
                  flush=True)

        finally:
            adapter.admission_pending = False
