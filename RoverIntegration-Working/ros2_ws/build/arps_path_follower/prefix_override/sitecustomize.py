import sys
if sys.prefix == '/usr':
    sys.real_prefix = sys.prefix
    sys.prefix = sys.exec_prefix = '/root/RoverIntegration-Working/ros2_ws/install/arps_path_follower'
