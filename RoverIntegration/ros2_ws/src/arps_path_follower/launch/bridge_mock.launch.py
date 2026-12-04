"""Integration with local Rebecca UnityBridge: paths come from bridge adapter."""
from launch import LaunchDescription
from launch.actions import SetEnvironmentVariable
from launch_ros.actions import Node


def generate_launch_description():
    return LaunchDescription([
        SetEnvironmentVariable('ROS_DOMAIN_ID', '77'),
        SetEnvironmentVariable('ROS_LOCALHOST_ONLY', '1'),
        Node(package='arps_control_arbiter_test', executable='arbiter_node',
             name='control_arbiter', output='screen'),
        Node(package='arps_path_follower', executable='path_follower',
             name='path_follower', output='screen',
             parameters=[{'simulation_only': True, 'enable_motion': True}]),
        Node(package='arps_path_follower', executable='mock_rover',
             name='mock_rover', output='screen',
             parameters=[{'publish_sample_path': False}]),
    ])
