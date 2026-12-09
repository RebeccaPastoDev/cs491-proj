using UnityEngine;
using TMPro;

public class ROSHUD : MonoBehaviour
{
    [Header("Telemetry Sources")]
    public RoverROSTelemetryReceiver rosReceiver;
    public UnityBridgeClient bridgeClient;
    public bool useBridgeMode = false;
    public Transform rover;
    public Rigidbody roverRigidbody;

    public string PositionText { get; private set; } = "N/A";
    public string SpeedText { get; private set; } = "N/A";
    public string HeadingText { get; private set; } = "N/A";
    public string BatteryText { get; private set; } = "N/A";

    [Header("Settings")]
    public bool useROSWhenAvailable = true;

    public string BridgeSourceLabel
    {
        get
        {
            if (bridgeClient == null || !bridgeClient.TelemetryActive)
                return "N/A";

            switch (bridgeClient.telemetrySource)
            {
                case "recorded":
                case "recorded_physical_rover":
                    return "Recorded";
                case "synthetic":
                    return "Synthetic";
                case "ros2_unverified":
                    return "ROS (Unverified)";
                default:
                    return "Unknown";
            }
        }
    }

    void LateUpdate()
    {
        if (useBridgeMode)
        {
            bool active = bridgeClient != null && bridgeClient.TelemetryActive;
            bool odom = active && bridgeClient.hasOdometry;
            string source = BridgeSourceLabel;
            Vector3 p = odom ? bridgeClient.bridgePosition : Vector3.zero;
            string pos = odom ? $"X: {p.x:F1} Y: {p.y:F1} Z: {p.z:F1} ({source})" : "N/A";
            string spd = odom ? $"{bridgeClient.bridgeSpeed:F2} m/s" : "N/A";
            string hdg = odom ? $"{bridgeClient.bridgeHeading:F1}°" : "N/A";
            string bat = active && bridgeClient.hasBattery ? $"{bridgeClient.batteryVoltage:F1} V" : "N/A";
            PositionText = pos;
            SpeedText = spd;
            HeadingText = hdg;
            BatteryText = bat;
            return;
        }
        BatteryText = "N/A";

        if (rover == null)
            return;

        bool useROS =
            useROSWhenAvailable &&
            rosReceiver != null &&
            rosReceiver.telemetryActive;

        Vector3 position;
        float speed;
        float heading;

        if (useROS)
        {
            position = rosReceiver.rosPosition;
            speed = rosReceiver.rosSpeed;
            heading = rosReceiver.rosHeading;
        }
        else
        {
            position = rover.position;

            speed = roverRigidbody != null
                ? roverRigidbody.linearVelocity.magnitude
                : 0f;

            heading = rover.eulerAngles.y;
        }

        string positionValue =
            $"X: {position.x:F1}  " +
            $"Y: {position.y:F1}  " +
            $"Z: {position.z:F1}";

        string speedValue = $"{speed:F2} m/s";
        string headingValue = $"{heading:F1}°";

        PositionText = positionValue;
        SpeedText = speedValue;
        HeadingText = headingValue;
    }

}
