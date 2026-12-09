import asyncio

HOST = "127.0.0.1"
PORT = 8765
CONTAINER = "yahboom-ros2"

# Connect to UnityBridge from inside the Docker network.
DOCKER_RELAY = """
import socket
import sys
import threading
import os

sock = socket.create_connection(("127.0.0.1", 8765), timeout=5)
sock.settimeout(None)

def forward_input():
    try:
        while True:
            data = os.read(0, 65536)
            if not data:
                break
            sock.sendall(data)
    except OSError:
        pass
    finally:
        try:
            sock.shutdown(socket.SHUT_WR)
        except OSError:
            pass

threading.Thread(target=forward_input, daemon=True).start()

try:
    while True:
        data = sock.recv(65536)
        if not data:
            break
        sys.stdout.buffer.write(data)
        sys.stdout.buffer.flush()
finally:
    sock.close()
"""

async def handle_client(reader, writer):
    process = None
    tasks = []

    print("Client connected", flush=True)

    try:
        process = await asyncio.create_subprocess_exec(
            "docker", "exec", "-i", CONTAINER,
            "python3", "-u", "-c", DOCKER_RELAY,
            stdin=asyncio.subprocess.PIPE,
            stdout=asyncio.subprocess.PIPE
        )

        async def forward_to_docker():
            while data := await reader.read(65536):
                process.stdin.write(data)
                await process.stdin.drain()

        async def forward_to_windows():
            while data := await process.stdout.read(65536):
                writer.write(data)
                await writer.drain()

        tasks = [
            asyncio.create_task(forward_to_docker()),
            asyncio.create_task(forward_to_windows())
        ]

        # Close the connection when either direction disconnects.
        await asyncio.wait(
            tasks,
            return_when=asyncio.FIRST_COMPLETED
        )

    except Exception as error:
        print(f"Relay error: {error}", flush=True)

    finally:
        for task in tasks:
            task.cancel()

        await asyncio.gather(*tasks, return_exceptions=True)

        if process is not None:
            process.stdin.close()
            try:
                await asyncio.wait_for(process.wait(), timeout=2)
            except asyncio.TimeoutError:
                process.kill()
                await process.wait()

        writer.close()
        await writer.wait_closed()
        print("Client disconnected", flush=True)

async def main():
    server = await asyncio.start_server(
        handle_client, HOST, PORT
    )

    print("ARPS WINDOWS-DOCKER RELAY", flush=True)
    print(f"Listening: {HOST}:{PORT}", flush=True)
    print(f"Target container: {CONTAINER}", flush=True)
    print("Waiting for Unity connection...", flush=True)

    async with server:
        await server.serve_forever()

if __name__ == "__main__":
    try:
        asyncio.run(main())
    except KeyboardInterrupt:
        print("Relay stopped.")
