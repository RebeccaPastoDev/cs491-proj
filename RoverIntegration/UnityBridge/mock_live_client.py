"""Windows-friendly sample client for the extension's synthetic live mode."""
import argparse
import asyncio
import json
from pathlib import Path

import websockets


async def next_type(ws, wanted):
    async def receive():
        while True:
            msg = json.loads(await ws.recv())
            if msg.get("type") == wanted:
                return msg
    return await asyncio.wait_for(receive(), timeout=5.0)


async def main(uri, mission_path):
    async with websockets.connect(uri) as ws:
        t = await next_type(ws, "telemetry")
        assert t["source"] == "synthetic"
        assert t["is_live"] is True
        assert t["physical_execution_enabled"] is False
        assert t["battery"]["raw_value"] == 78
        assert t["battery"]["voltage_v"] == 7.8
        assert t["odometry"]["linear_velocity_m_s"]["x"] == 0.04
        assert t["control"]["approved_velocity_m_s"] == 0.08
        assert t["lidar"]["ranges_m"][1] is None
        for topic in ("battery","odometry","imu","lidar","mission","control"):
            assert t["streams"][topic]["status"] == "fresh"
        print("PASS: synthetic six-topic live telemetry; strict JSON; no motor command")

        with open(mission_path, encoding="utf-8") as stream:
            mission = json.load(stream)
        await ws.send(json.dumps(mission, allow_nan=False))
        ack = await next_type(ws, "mission_ack")
        assert ack["accepted"] is True
        assert ack["physical_execution_enabled"] is False
        assert ack["mission"]["execution_enabled"] is False
        assert len(ack["mission"]["ros_waypoints_m"]) == 4
        print("PASS: original UnityBridge mission ACK / coordinate conversion")
    async with websockets.connect(uri) as ws:
        t = await next_type(ws, "telemetry")
        assert t["source"] == "synthetic"
        print("PASS: disconnect / reconnect")
    print("SYNTHETIC LIVE BRIDGE WEBSOCKET TEST PASSED")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--uri",default="ws://127.0.0.1:8766")
    ap.add_argument("--mission",
        default=str(Path(__file__).with_name("sample_mission.json")))
    args=ap.parse_args()
    asyncio.run(main(args.uri, args.mission))
