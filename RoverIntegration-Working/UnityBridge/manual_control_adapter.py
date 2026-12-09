import math
import os

from geometry_msgs.msg import Twist
from std_srvs.srv import Trigger


class ManualControlAdapter:

    MAX_LINEAR = 0.05
    MAX_ANGULAR = 0.15

    def __init__(self, node):
        if (
            os.environ.get("ROS_DOMAIN_ID") != "20"
            or os.environ.get("ROS_LOCALHOST_ONLY") != "0"
        ):
            raise RuntimeError("Incorrect physical ROS environment")

        self.node = node

        self.publisher = node.create_publisher(
            Twist, "/cmd_vel_manual", 1
        )

        self.clients = {
            action: node.create_client(
                Trigger, f"/control/{action}"
            )
            for action in (
                "authorize_manual",
                "disarm",
                "stop",
                "reset_stop",
            )
        }

    def publish_velocity(self, linear, angular):
        linear = float(linear)
        angular = float(angular)

        if (
            not math.isfinite(linear)
            or not math.isfinite(angular)
            or abs(linear) > self.MAX_LINEAR + 1e-8
            or abs(angular) > self.MAX_ANGULAR + 1e-8
        ):
            self.zero()
            raise ValueError("Invalid manual velocity")

        message = Twist()
        message.linear.x = max(-self.MAX_LINEAR, min(self.MAX_LINEAR, linear))
        message.angular.z = max(-self.MAX_ANGULAR, min(self.MAX_ANGULAR, angular))
        self.publisher.publish(message)

    def zero(self):
        self.publisher.publish(Twist())

    def request(self, action):
        if action not in self.clients:
            raise ValueError("Unknown control action")

        self.zero()

        client = self.clients[action]

        if not client.service_is_ready():
            raise RuntimeError("Control service unavailable")

        return client.call_async(Trigger.Request())

    def disconnect(self):
        self.zero()

        if self.clients["disarm"].service_is_ready():
            self.clients["disarm"].call_async(
                Trigger.Request()
            )
