#!/usr/bin/env bash
set -eo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Restrict autonomous execution to isolated simulation.
export ROS_DOMAIN_ID=77
export ROS_LOCALHOST_ONLY=1

source /opt/ros/humble/setup.bash
source "$ROOT/ros2_ws/install/setup.bash"

PIDS=()

# Shut down backend processes when the launcher exits.
cleanup() {
    trap - EXIT INT TERM
    echo "Stopping simulation backend..."
    for pid in "${PIDS[@]}"; do
        kill -TERM "$pid" 2>/dev/null || true
    done
    wait || true
}

trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

echo "Starting Control Arbiter (simulation only)..."
python3 -u "$ROOT/ControlArbiter/arbiter_node.py" \
    --ros-args \
    -p execution_mode:=simulation \
    -p enable_physical_output:=false &
PIDS+=("$!")

echo "Starting Path Follower and Mock Rover..."
ros2 launch \
    "$ROOT/ros2_ws/src/arps_path_follower/launch/unified_simulation.launch.py" &
PIDS+=("$!")

sleep 3

# Ensure the initial backend processes are still running.
for pid in "${PIDS[@]}"; do
    kill -0 "$pid"
done

echo "Starting UnityBridge..."
cd "$ROOT/UnityBridge"

python3 -u -B unity_bridge_live.py \
    --mode live \
    --source ros \
    --enable-sim-missions &
PIDS+=("$!")

echo "Simulation backend launched."
echo "Physical execution: DISABLED"
echo "Press Ctrl+C to stop the backend."

# Shut down the backend if any supervised process exits.
wait -n "${PIDS[@]}"
