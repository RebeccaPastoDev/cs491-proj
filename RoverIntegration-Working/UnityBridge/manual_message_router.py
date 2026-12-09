import asyncio
import json
import unity_bridge as upstream


class SingleMessageSocket:
    def __init__(self, websocket, raw):
        self.websocket = websocket
        self.raw = raw

    async def __aiter__(self):
        yield self.raw

    async def send(self, message):
        await self.websocket.send(message)


async def receive_manual_messages(
    websocket, state, scale, adapter
):
    authorized = False

    try:
        async for raw in websocket:
            print("[CONTROL RX]", raw, flush=True)
            try:
                message = json.loads(raw)
            except (ValueError, TypeError):
                adapter.disconnect()
                authorized = False
                continue

            if not isinstance(message, dict):
                adapter.disconnect()
                authorized = False
                continue

            kind = message.get("type")

            if kind not in (
                "manual_control",
                "control_action",
            ):
                await upstream.receive_messages(
                    SingleMessageSocket(websocket, raw),
                    state,
                    scale,
                )
                continue

            response = {
                "type": "control_ack",
                "accepted": False,
                "physical_execution_enabled": False,
            }

            try:
                if kind == "control_action":
                    action = message.get("action")
                    authorized = False
                    response["action"] = action

                    future = adapter.request(action)
                    deadline = (
                        asyncio.get_running_loop().time() + 2.0
                    )

                    while not future.done():
                        if (
                            asyncio.get_running_loop().time()
                            >= deadline
                        ):
                            future.cancel()
                            raise TimeoutError(
                                "Control service timeout"
                            )
                        await asyncio.sleep(0.01)

                    result = future.result()
                    response["accepted"] = bool(result.success)
                    response["message"] = result.message

                    authorized = (
                        action == "authorize_manual"
                        and result.success
                    )

                    if authorized:
                        adapter.zero()

                elif kind == "manual_control":
                    if not authorized:
                        raise RuntimeError(
                            "Manual control not authorized"
                        )

                    adapter.publish_velocity(
                        message["linear"],
                        message["angular"],
                    )

                    response["accepted"] = True

            except Exception as error:
                authorized = False
                adapter.disconnect()
                response["error"] = str(error)

            print("[CONTROL ACK]", response, flush=True)
            await websocket.send(
                json.dumps(response, allow_nan=False)
            )

    finally:
        adapter.disconnect()
