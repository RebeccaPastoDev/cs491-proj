# Lunar Rover Digital Twin — Rover and Integration

Technical reference for developers maintaining the rover and integration subsystems.

## 1. System architecture and ownership

The project separates virtual mission planning, middleware, and physical control. Unity and A* supply the virtual environment and planned waypoints. Middleware validates and translates mission data; the Path Follower requests motion. The Control Arbiter is the authority for approved velocity output.

```mermaid
flowchart TD
 U[Unity + A*] <--> M[Unified middleware + Path Follower]
 M -->|/cmd_vel_auto| A[Control Arbiter]
 Q[Qt interface] -->|/cmd_vel_manual| A
 A -->|Authorized manual output| R[Physical rover]
 R -.->|Telemetry| Q
```

Ownership: Unity and A* developers own virtual planning and visualization; the middleware team owns unified middleware and Path Follower development; the rover integration lead owns Qt, Control Arbiter, physical hardware and hardware validation. The bridge is a shared integration boundary. Physical autonomous output is disabled; the autonomous pipeline has been tested with a mock rover only.

## 2. Physical rover and development setup

The Yahboom YB-EET01 V2.0 is a terrestrial prototype, not lunar-rated hardware. Its ESP32-S3 communicates with a micro-ROS Agent over Wi-Fi/UDP (port 8090). The agent exposes rover messages to ROS 2 Humble. Motors and wheel encoders support movement and estimated odometry; LiDAR, IMU and battery measurements provide telemetry.

| Tool / component | Purpose |
| --- | --- |
| Windows, WSL 2, Ubuntu | Linux development environment |
| Docker | Consistent ROS and isolated test environments |
| ROS 2 Humble / micro-ROS | Topics, services and embedded communication |
| Qt / C++ / CMake | Desktop interface and build system |
| Python 3 / WebSockets | Control, middleware, recording and testing |
| Git / GitHub | Version control and team collaboration |

### Runtime containers

| Container | Role |
| --- | --- |
| yahboom-micro-ros-agent | UDP bridge to embedded rover |
| yahboom-ros2 | ROS nodes and development tools |
| lunar-rover-qt-gui | Qt desktop application |
| arps-live-integration-test | Temporary network-isolated integration tests |

### Environment separation

| Setting | Physical manual | Simulation |
| --- | --- | --- |
| ROS_DOMAIN_ID | 20 | 77 |
| ROS_LOCALHOST_ONLY | 0 | 1 |
| Approved output | /cmd_vel (explicit enable) | /cmd_vel_arbiter_test |

Source /opt/ros/humble/setup.bash before using ROS commands. Simulation tests also use network isolation and application guards; domain separation alone is not a safety guarantee. The rover and agent must share reachable network settings for physical communication.

## 3. ROS 2 communication

Topics carry continuous messages; services provide request-response authorization. Qt subscribes directly to sensor topics. The read-only UnityBridge adapter normalizes ROS messages into JSON. Sensor subscriptions use compatible sensor-data QoS settings.

| Topic | Message type / purpose |
| --- | --- |
| /battery | std_msgs/msg/UInt16; raw voltage ÷ 10 |
| /odom_raw | nav_msgs/msg/Odometry; pose and velocity |
| /imu | sensor_msgs/msg/Imu; inertial measurements |
| /scan | sensor_msgs/msg/LaserScan; distance readings |
| /cmd_vel_manual | geometry_msgs/msg/Twist; Qt requests |
| /cmd_vel_auto | geometry_msgs/msg/Twist; Path Follower requests |
| /cmd_vel_arbiter_test | geometry_msgs/msg/Twist; simulation output |
| /cmd_vel | geometry_msgs/msg/Twist; physical output |
| /mission/path | nav_msgs/msg/Path; ordered waypoints |
| /mission/status | std_msgs/msg/String; JSON mission status |
| /control_state | std_msgs/msg/String; JSON arbiter status |

### Services

Control services use std_srvs/srv/Trigger: /control/authorize_manual, /control/authorize_auto, /control/disarm, /control/stop and /control/reset_stop. Path Follower services include /mission/authorize and /mission/cancel. Resetting STOP returns the arbiter to IDLE, not to authorized movement.

### Read-only diagnostics

```bash
source /opt/ros/humble/setup.bash
ros2 topic list
ros2 topic echo /odom_raw --once
ros2 topic echo /battery --once
ros2 topic info /odom_raw --verbose
ros2 node list
ros2 service list
```

Use the appropriate ROS environment. Do not publish directly to movement topics during routine diagnostics.

## 4. Qt interface and Control Arbiter

The C++ Qt interface displays battery, odometry, IMU, LiDAR, connection status and control feedback. It distinguishes requested velocity from measured movement. Manual control requires authorization; directional buttons use hold-to-move behavior and request zero on release. Focus loss and unavailable feedback disable controls.

| State | Meaning |
| --- | --- |
| IDLE | No movement authorized |
| MANUAL | Manual requests permitted |
| AUTO | Autonomous requests permitted in simulation only |
| STOP_LATCHED | Movement prohibited until explicit reset |

The Python arbiter starts idle and checks authorization, command age, odometry age, finite values, supported axes and velocity limits. Manual control can take priority over AUTO in simulation. The command and odometry timeouts are 0.5 seconds; approved output is published at approximately 20 Hz.

| Command limits | Linear | Angular |
| --- | --- | --- |
| Simulation | 0.10 m/s | 0.30 rad/s |
| Physical manual | 0.05 m/s | 0.15 rad/s |

These are command limits, not verified physical speed limits. Measured odometry can exceed commanded limits; investigate discrepancies before relying on physical speed estimates. The software STOP latch is not a certified emergency stop. An independent embedded watchdog stopping within one second has not been demonstrated. Physical operation requires supervision and access to the power switch.

### Build and launch context

The existing ROS-enabled development container builds the Qt application with CMake. The GUI runs in the Qt container with WSLg display support. The following build command assumes the existing configured build directory; it is not a fresh-install recipe.

```bash
docker exec yahboom-ros2 bash -lc 'source /opt/ros/humble/setup.bash && cmake --build /root/LunarRoverUI/build_ros -j1'
```

The physical configuration requires explicit enablement of arbiter output and matching ROS settings. Physical autonomous authorization is rejected. Use the isolated simulation environment for navigation development.

## 5. UnityBridge integration

UnityBridge is a Python WebSocket server providing a JSON interface for telemetry and mission validation. The default endpoint is ws://127.0.0.1:8765; dynamic packets are sent approximately every 100 ms. The endpoint is local-only and unauthenticated; do not expose it publicly. Unity and the server need compatible host/network placement.

| Mode | Source / dependency |
| --- | --- |
| recorded | Original static snapshot; no ROS |
| live / synthetic | Generated changing telemetry; no ROS |
| playback | Historical physical sensor recording; no ROS |
| live / ros | Read-only ROS 2 subscriptions; isolated domain 77 |

### Starting the bridge

Run from `RoverIntegration/UnityBridge` in a checkout containing the extended bridge. Python and the requirements file are needed. The tested WebSockets version is 10.4.

```bash
python -m pip install -r requirements.txt
python unity_bridge_live.py --mode recorded
python unity_bridge_live.py --mode live --source synthetic
python unity_bridge_live.py --mode playback
```

Choose one server mode at a time. Playback starts immediately, runs once at original speed by default, and uses the neighboring RoverTelemetry archive. Restart to replay; --playback-speed changes timing. Specify the server port explicitly when running the mock client to avoid mismatched defaults.

```bash
python mock_live_client.py --uri ws://127.0.0.1:8765
```

For ROS mode, run the following in an isolated ROS 2 Humble environment. Start ros2_synthetic_publishers.py in a second terminal with the same ROS settings to supply test messages.

```bash
source /opt/ros/humble/setup.bash
export ROS_DOMAIN_ID=77
export ROS_LOCALHOST_ONLY=1
python3 unity_bridge_live.py --mode live --source ros
```

The ROS adapter has been tested with synthetic ROS publishers, not direct physical rover telemetry. Validate the Unity application separately against the backend before deploying changes.

## 6. Telemetry and mission contract

Dynamic packets use schema version 1.0. The original static mode retains its legacy packet format. The dynamic fields below are intended for HUD and rover visualization.

| Field | Meaning |
| --- | --- |
| type / schema_version | Message category / protocol version |
| telemetry_mode / source | Recorded or live classification / origin |
| rover_id / timestamp_utc | Rover identity / packet generation time |
| is_live | Fresh dynamic data; false for historical playback |
| physical_execution_enabled | False in bridge telemetry; not a motor safety mechanism |
| battery / odometry / imu / lidar | Normalized sensor payloads |
| mission / control | Status objects when available |
| streams | Per-stream freshness, age, timestamps and errors |

Freshness states are never_received, fresh and stale. The default threshold is three seconds; stale payloads become null. Invalid LiDAR ranges become null. Playback freshness refers to replayed samples, not current hardware. Historical mission and control payloads are excluded.

### Mission and coordinate conversion

Mission requests include an identifier, name, coordinate frame and ordered waypoints. The bridge validates the request and returns a mission acknowledgment; acceptance does not authorize motion. A separate test-only ROS ingress forwards validated waypoints to the Path Follower. The tested mock mission uses the fetch_water mission name.

```text
ROS X = Unity Z * 0.03048
ROS Y = -Unity X * 0.03048
Unity X = -ROS Y / 0.03048
Unity Z = ROS X / 0.03048
```

The provisional scale maps ten Unity units to one physical foot and assumes aligned origins and headings. Physical navigation needs calibration. Unity scripts should deserialize JSON, distinguish message types and sources, handle null/stale data and reconnects, convert coordinates, and update Unity objects on the main thread.

## 7. Recording and validation

ROS bag recording captures sensor measurements, movement requests, approved commands and control status using SQLite3 storage. Exporting the messages to JSON Lines allows offline analysis and playback without ROS 2.

Recordings include `/battery`, `/odom_raw`, `/imu`, `/scan`, `/cmd_vel_manual`, `/cmd_vel` and `/control_state`. Never replay recorded movement commands into a physical ROS environment.

Archive: RoverIntegration/RoverTelemetry/manual_drive_01.tar.gz. Contains metadata.yaml, manual_drive_01_0.db3 and manual_drive_01.jsonl under manual_drive_01/. Playback reads only the four sensor topics, preserves original sensor timestamps and relative timing, and does not publish ROS messages. Odometry is estimated, asynchronous and may contain discontinuities; it is not ground truth.

### Regression testing reference

| Component | Observed result |
| --- | --- |
| Control Arbiter | 16 core + 11 ROS integration + 3 configuration checks passed |
| Qt / physical manual | Elevated and supervised ground movement; release-to-stop observed |
| Mock navigation pipeline | Mission completed within 0.12 m arrival tolerance; final approved zero; no /cmd_vel publishers |
| UnityBridge | Static compatibility, synthetic telemetry, mission ACK and reconnect passed |
| ROS telemetry adapter | Six streams received; stale detection, recovery and changing odometry passed |
| Historical playback | Four sensor streams and changing recorded position observed |

The dropout test confirmed stale status after publishers stopped, not exact transition latency. Repeat regression tests after integrating or modifying components. Physical autonomous navigation must remain disabled until separately validated, including independent watchdog behavior.
