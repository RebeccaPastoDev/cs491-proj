# ARPS Path Follower — Control Arbiter Integration Variant

This is the **updated simulation-only** Path Follower package. It replaces the earlier direct mock rover velocity subscription with an arbiter-approved command chain.

**Read the full top-level `README_ENGLISH_START_HERE.md` for build instructions, correct launch commands, and testing.** The original Path Follower's standalone README was superseded because the architecture changed.

- `/mission/path` (`nav_msgs/Path`): pending route, `odom_frame`, meters.
- `/odom_raw` (`nav_msgs/Odometry`): synthetic robot odometry.
- `/control_state` (`std_msgs/String` containing arbiter JSON): must show fresh, explicit `auto` authorization.
- `/cmd_vel_auto` (`geometry_msgs/Twist`): velocity REQUEST from follower, never a physical motor command.
- `/cmd_vel_arbiter_test` (`geometry_msgs/Twist`): APPROVED output from test arbiter, **only input** the mock rover follows.
- `/mission/status`: follower progress/state.

### Simulated ROS 2 workflow

`ros2 launch arps_path_follower isolated_mock.launch.py` starts the follower, arbiter compatibility harness, and mock. In another isolated shell run `ros2 run arps_path_follower authorize_sim` to request both simulation authorizations. The mock stops if it hasn't received approved commands for 0.25 seconds.

To run Rebecca's **real** Arbiter code from GitHub, launch her `control-arbitor/arbiter_node.py` separately and start `ros2 launch arps_path_follower with_official_arbiter.launch.py`. Do not start two arbiters concurrently.

To ingest Rebecca's UnityBridge validated mission into ROS, use `bridge_mock.launch.py` and `ros2 run arps_path_follower bridge_ros_ingress`. The ACK alone never authorizes motion.

**NO real hardware; NO publisher to physical `/cmd_vel`; provisional speed limits are not certified for physical use.**
