# ARPS Rover Integration

Unified integration package for the ARPS rover project.

This package supports independent development of Unity visualization,
A* path planning, ROS 2 middleware, and rover control without requiring
access to the physical rover.

## 1. Components

| Component | Responsibility |
|---|---|
| Qt-ROS2-Framework | Operator GUI, manual control, and telemetry |
| ControlArbiter | Movement authorization and command arbitration |
| UnityBridge | WebSocket communication, telemetry, and mission validation |
| ros2_ws | ROS 2 Path Follower and Mock Rover |
| RoverTelemetry | Recorded physical rover sensor dataset |
| Documentation | Unity and A* integration references |
| start_simulation.sh | Unified simulation backend launcher |

## 2. Requirements

Recommended environment:

- Ubuntu 22.04 or WSL2 with Ubuntu 22.04
- ROS 2 Humble
- Python 3.10
- colcon
- Python dependencies listed in UnityBridge/requirements.txt
- Qt development dependencies for building the optional operator GUI

The physical rover and micro-ROS Agent are not required for simulation.

## 3. Backend Setup

Run these commands inside the Linux environment containing ROS 2 Humble.

From the RoverIntegration directory:

    source /opt/ros/humble/setup.bash
    python3 -m pip install -r UnityBridge/requirements.txt
    cd ros2_ws
    colcon build --packages-select arps_path_follower
    cd ..
    chmod +x start_simulation.sh

Install any missing ROS package dependencies before building.

## 4. Running the Unified Backend

### Standard Simulation

    ./start_simulation.sh

Starts:

- Control Arbiter
- Path Follower
- Mock Rover
- UnityBridge live ROS telemetry server

Autonomous mission execution through UnityBridge is disabled by default.

### Experimental Autonomous Simulation

    ./start_simulation.sh --enable-sim-missions

Enables validated mission submission to the simulated ROS 2 pipeline.

Mission execution is experimental and requires further team testing.

Both modes use:

    ROS_DOMAIN_ID=77
    ROS_LOCALHOST_ONLY=1

Physical execution remains disabled.

Press Ctrl+C to stop the backend.

## 5. Unity Connection

Default WebSocket endpoint:

    ws://127.0.0.1:8765

The server binds to localhost within its execution environment.

When using Docker, the server's localhost is not automatically
accessible from Windows. A local forwarding configuration or shared
execution environment is required.

Do not expose the WebSocket server publicly.

Refer to UnityBridge/README.md and sample_mission.json for the
message interface. The current implementation is authoritative
where older handoff documents differ.

## 6. Recorded Telemetry

Recorded telemetry allows Unity development without physical hardware.

From RoverIntegration:

    tar -xzf RoverTelemetry/manual_drive_01.tar.gz

Dataset contents:

- Original ROS bag
- JSONL export
- Recording metadata
- Duration: 368.52 seconds
- Total messages: 30,084

Recorded topics:

- /odom_raw
- /imu
- /scan
- /battery
- /cmd_vel_manual
- /cmd_vel
- /control_state

Never replay recorded commands to physical hardware.

### Recorded Snapshot Server

    cd UnityBridge
    python3 unity_bridge_live.py --mode recorded

### Recorded Sensor Playback

    cd UnityBridge
    python3 unity_bridge_live.py --mode playback

Playback uses the recorded sensor streams, not historical movement
commands. Recorded telemetry is identified as historical data.

### Synthetic Telemetry

    cd UnityBridge
    python3 unity_bridge_live.py --mode live --source synthetic

Run only one WebSocket server on port 8765 at a time.

## 7. Mission and Coordinate Interface

The supported mission is fetch_water.

Unity submits ordered waypoints using Unity world X and Z coordinates.
UnityBridge validates and converts the waypoints into ROS coordinates.

Current provisional conversion:

    ROS x = Unity z * 0.03048
    ROS y = -Unity x * 0.03048

ROS coordinates are expressed in meters.

The scale, starting position, and heading alignment require calibration
before any physical autonomous operation.

A successful mission acknowledgment confirms acceptance, not completion.

The supplied sample mission is a simulation fixture, not a physically
validated navigation route.

## 8. Validation Completed

- Qt application compiled successfully.
- 16 Control Arbiter unit tests passed.
- 11 ROS integration tests passed.
- 3 physical configuration checks passed.
- Supervised physical manual driving tested.
- Directional controls and release-to-stop tested.
- Recorded telemetry transmission verified.
- Recorded sensor playback verified.
- Synthetic and live ROS telemetry streaming verified.
- Telemetry stale-data detection and recovery verified.
- Separate simulated autonomous pipeline completed a mission.
- Unified backend startup verified.
- Unified mission acceptance and simulated movement demonstrated.
- Qt application launched alongside the unified backend.

The revised opt-in launcher passed Bash syntax validation.
A clean installation on another machine remains to be verified.

## 9. Known Issues and Limitations

### Unified Autonomous Simulation

Intermittent feedback timeouts caused mission cancellation during
unified simulation testing.

An independent clock diagnostic detected backward system-clock jumps
inside the Docker environment while the monotonic clock remained stable
during that diagnostic.

The relationship between the clock anomaly and mission cancellation
has not been conclusively established.

Existing safety timeout thresholds have been preserved.

### Qt Coexistence

Qt launches alongside the unified backend, but telemetry communication
between the separate Docker containers remains unverified.

### Physical Rover

- Physical autonomous execution remains disabled.
- Independent firmware stopping behavior within one second has not
  been demonstrated.
- Recorded odometry velocities exceeded configured command limits.
- Coordinate alignment and scale require calibration.
- Recorded sensor streams are asynchronous.
- No firmware changes were made.

Physical autonomous operation is not certified.

## 10. Team Integration Tasks

### Unity

- Connect the Unity application to the WebSocket interface.
- Visualize recorded, synthetic, and live telemetry.
- Submit validated missions and interpret mission status.
- Verify coordinate alignment with the A* implementation.

### A* Path Planning

- Generate ordered waypoints for the Fetch Water mission.
- Verify starting position, destination, and coordinate conventions.
- Validate route geometry and obstacle clearance.

### Middleware and Path Follower

- Investigate intermittent unified mission cancellation.
- Verify feedback timing and mission completion.
- Validate cancellation and movement authorization behavior.
- Confirm the unified backend on additional environments.

### Shared Integration

- Verify Windows-to-backend WebSocket connectivity.
- Verify Qt and unified backend telemetry coexistence.
- Reconcile provisional mission and telemetry schemas.
- Report reproducible integration issues through GitHub.

## 11. Safety

Simulation:

    ROS_DOMAIN_ID=77
    ROS_LOCALHOST_ONLY=1

Physical rover configuration:

    ROS_DOMAIN_ID=20
    ROS_LOCALHOST_ONLY=0

The unified simulation backend uses /cmd_vel_arbiter_test,
not the physical /cmd_vel output.

Keep the physical rover powered off during simulation development.

Do not enable physical autonomous execution or bypass the Control
Arbiter's safety mechanisms.

Physical manual testing requires separate configuration and supervision.

