from setuptools import setup
from glob import glob
import os

package_name = 'arps_path_follower'
setup(
    name=package_name,
    version='0.1.0',
    packages=[package_name],
    package_data={package_name: ['sample_mission.json']},
    data_files=[
        ('share/ament_index/resource_index/packages', ['resource/' + package_name]),
        ('share/' + package_name, ['package.xml']),
        (os.path.join('share', package_name, 'launch'), glob('launch/*.launch.py')),
    ],
    install_requires=['setuptools'],
    zip_safe=True,
    maintainer='ARPS student team',
    maintainer_email='maintainer@example.invalid',
    description='Simulation-only sequential ROS 2 path follower with explicit authorization.',
    license='MIT',
    entry_points={'console_scripts': [
        'path_follower = arps_path_follower.node:main',
        'mock_rover = arps_path_follower.mock_rover:main',
        'offline_demo = arps_path_follower.offline_demo:main',
        'bridge_ros_ingress = arps_path_follower.bridge_ros_ingress:main',
        'authorize_sim = arps_path_follower.authorize_sim:main',
        'verify_pipeline = arps_path_follower.verify_ros2_pipeline:main',
    ]},
)
