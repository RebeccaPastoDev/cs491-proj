"""Use team arbiter from GitHub as a separately started process.

This launch starts only Path Follower and simulation Mock Rover. Start the
ACTUAL GitHub control-arbitor/arbiter_node.py in another terminal before it.
"""
from launch import LaunchDescription
from launch.actions import SetEnvironmentVariable
from launch_ros.actions import Node


def generate_launch_description():
    return LaunchDescription([
        SetEnvironmentVariable('ROS_DOMAIN_ID', '77'),
        SetEnvironmentVariable('ROS_LOCALHOST_ONLY', '1'),
        Node(package='arps_path_follower', executable='path_follower',
             output='screen', parameters=[{'simulation_only': True,
                                           'enable_motion': True}]),
        Node(package='arps_path_follower', executable='mock_rover',
             output='screen', parameters=[{'publish_sample_path': False}]),
    ])
