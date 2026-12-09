using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// When Assign Mission starts the team's A* navigation, writes that route
// relative to the on-screen rover (meters forward / left) for the real rover.
// If navigation is paused or reset, it asks the arbiter to disarm.
public class PhysicalRouteExport : MonoBehaviour
{
    public LunarWaypointFollower follower;
    public UnityBridgeClient bridge;
    public bool sendToPhysicalRover = false;
    private bool wasFollowing;
    public float metersPerUnityUnit = 0.00635f; // 0.25 inch
    public string outputPath = "C:/ARPS/route.json";

    [Serializable] private class Point { public float forward; public float left; }
    [Serializable] private class Route { public List<Point> points = new List<Point>(); }

    async void Update()
    {
        if (follower == null) follower = FindFirstObjectByType<LunarWaypointFollower>();
        if (follower == null) return;

        bool following = follower.IsFollowingPath;
        if (following == wasFollowing) return;
        wasFollowing = following;
        if (!sendToPhysicalRover) return;

        if (following)
        {
            Export();
        }
        else if (!follower.ReachedDestination && bridge != null && bridge.isConnected)
        {
            await bridge.SendMessageToBridge(
                "{\"type\":\"control_action\",\"action\":\"disarm\"}");
            Debug.Log("[Route Export] Navigation paused or reset: disarm sent");
        }
    }

    void Export()
    {
        if (follower == null || follower.roverController == null || !follower.HasPath)
        {
            Debug.LogWarning("[Route Export] No A* path yet. Assign a mission first.");
            return;
        }

        Transform rover = follower.roverController.transform;
        Quaternion toRover = Quaternion.Inverse(Quaternion.Euler(0f, rover.eulerAngles.y, 0f));
        Route route = new Route();
        Vector3 previous = rover.position;
        float length = 0f;

        foreach (Vector3 world in follower.PathPoints)
        {
            Vector3 local = toRover * (world - rover.position);
            route.points.Add(new Point
            {
                forward = local.z * metersPerUnityUnit,
                left = -local.x * metersPerUnityUnit
            });
            Vector3 step = world - previous;
            step.y = 0f;
            length += step.magnitude * metersPerUnityUnit;
            previous = world;
        }

        File.WriteAllText(outputPath, JsonUtility.ToJson(route));
        Debug.Log("[Route Export] " + route.points.Count + " points, " +
                  length.ToString("F2") + " m, saved to " + outputPath);
    }
}
