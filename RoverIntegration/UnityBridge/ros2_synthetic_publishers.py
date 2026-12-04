"""ROS 2 Humble isolated *sensor-only* sample publisher for validation.

Never publishes /cmd_vel, /cmd_vel_auto or any real motor commands.
Use in ROS_DOMAIN_ID=77, ROS_LOCALHOST_ONLY=1, with physical rover OFF.
"""
import argparse
import json
import math
import os


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--drop-topic",
        choices=("none","battery","odometry","imu","lidar","mission","control"),
        default="none",
        help="Omit one topic to validate freshness handling")
    args = parser.parse_args()
    if os.getenv("ROS_DOMAIN_ID") != "77" or os.getenv("ROS_LOCALHOST_ONLY") != "1":
        raise SystemExit("ISOLATED ROS SIMULATION ONLY: domain 77 / localhost")
    import rclpy
    from rclpy.node import Node
    from rclpy.qos import qos_profile_sensor_data
    from std_msgs.msg import String, UInt16
    from nav_msgs.msg import Odometry
    from sensor_msgs.msg import Imu, LaserScan

    rclpy.init()
    node = Node("arps_synthetic_telemetry_source")
    publishers = {
        "battery": node.create_publisher(UInt16, "/battery", qos_profile_sensor_data),
        "odometry": node.create_publisher(Odometry, "/odom_raw", qos_profile_sensor_data),
        "imu": node.create_publisher(Imu, "/imu", qos_profile_sensor_data),
        "lidar": node.create_publisher(LaserScan, "/scan", qos_profile_sensor_data),
        "mission": node.create_publisher(String, "/mission/status", 10),
        "control": node.create_publisher(String, "/control_state", 10),
    }
    counter = 0

    def tick():
        nonlocal counter
        stamp = node.get_clock().now().to_msg()
        battery = UInt16(); battery.data = 78
        odom = Odometry()
        odom.header.frame_id = "odom_frame"
        odom.header.stamp = stamp
        odom.child_frame_id = "base_footprint"
        odom.pose.pose.position.x = counter*.01
        odom.pose.pose.orientation.w = 1.
        odom.twist.twist.linear.x = .04
        odom.twist.twist.angular.z = .015
        imu = Imu()
        imu.header.frame_id = "imu_frame"; imu.header.stamp = stamp
        imu.orientation.w = 1.
        imu.angular_velocity.z = .015
        imu.linear_acceleration.z = 9.81
        scan = LaserScan()
        scan.header.frame_id = "laser_frame"; scan.header.stamp = stamp
        scan.angle_min = -math.pi
        scan.angle_max = math.pi
        scan.angle_increment = math.pi/180.
        scan.range_min = .12; scan.range_max = 8.
        scan.ranges = [1.2, float("nan"), float("inf"), .80]
        mission = String()
        mission.data = json.dumps(
            {"mission_id":"fetch_water_mock","state":"ACTIVE","waypoint_index":counter%4})
        control = String()
        control.data = json.dumps(
            {"state":"auto","approved_velocity_m_s":.08,
             "physical_execution_enabled":False})
        messages = {
            "battery": battery, "odometry": odom, "imu": imu,
            "lidar": scan, "mission": mission, "control": control}
        for k, msg in messages.items():
            if k != args.drop_topic:
                publishers[k].publish(msg)
        counter += 1

    timer = node.create_timer(.2, tick)
    node.get_logger().info("Publishing SYNTHETIC test topics only (not motor commands)")
    try:
        rclpy.spin(node)
    except KeyboardInterrupt:
        pass
    finally:
        timer.cancel()
        node.destroy_node()
        if rclpy.ok():
            rclpy.shutdown()


if __name__ == "__main__":
    main()
