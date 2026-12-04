using System.Collections.Generic;
using CesiumForUnity;
using UnityEngine;

[DefaultExecutionOrder(-10)]
public class LunarWaypointFollower : MonoBehaviour
{
    public MecanumRoverController roverController;
    public CesiumGeoreference moonGeoreference;

    const float WaypointRadius = 0.35f;
    const float LookAheadMeters = 0.75f;
    const float AutonomousThrottle = 0.2f;
    readonly List<Vector3> pathPoints = new List<Vector3>();
    int segmentIndex;
    bool isFollowingPath;

    public void SetPath(List<LunarNode> path)
    {
        if (isFollowingPath && roverController != null) roverController.StopAutonomous();
        isFollowingPath = false;
        pathPoints.Clear();
        segmentIndex = 0;
        if (path == null || path.Count < 2 || moonGeoreference == null) return;

        foreach (var node in path)
        {
            var fixedPosition = moonGeoreference.ellipsoid.LongitudeLatitudeHeightToCenteredFixed(node.position);
            var local = moonGeoreference.TransformEarthCenteredEarthFixedPositionToUnity(fixedPosition);
            var point = moonGeoreference.transform.TransformPoint(new Vector3((float)local.x, (float)local.y, (float)local.z));
            if (pathPoints.Count == 0 || (OnPlane(point) - OnPlane(pathPoints[pathPoints.Count - 1])).sqrMagnitude >= 0.0001f)
                pathPoints.Add(point);
        }
        Debug.Log($"Rover received {pathPoints.Count} A* path points.", this);
    }

    [ContextMenu("Place Rover At Path Start")]
    public void PlaceRoverAtPathStart()
    {
        if (!Application.isPlaying || roverController == null || moonGeoreference == null || pathPoints.Count < 2 ||
            !roverController.TryGetComponent<Rigidbody>(out var body))
        {
            Debug.LogWarning("Cannot reposition the rover. Check Play mode, the rover Rigidbody and the planned route.", this);
            return;
        }

        isFollowingPath = false;
        roverController.StopAutonomous();
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.position = pathPoints[0] + Vector3.up * 10f;
    }

    [ContextMenu("Start Following A* Path")]
    public void StartFollowingPath()
    {
        if (!Application.isPlaying || roverController == null || pathPoints.Count < 2)
        {
            Debug.LogWarning("Cannot start navigation. Check Play mode, the rover and the planned route.", this);
            return;
        }
        if ((OnPlane(pathPoints[0]) - OnPlane(roverController.transform.position)).sqrMagnitude > 25f)
        {
            Debug.LogWarning("Rover is too far from the A* path start.", this);
            return;
        }
        segmentIndex = 0;
        roverController.StopAutonomous();
        isFollowingPath = true;
    }

    void FixedUpdate()
    {
        if (!isFollowingPath || roverController == null) return;

        var rover = roverController.transform;
        var position = OnPlane(rover.position);
        while (segmentIndex < pathPoints.Count - 1 &&
            (position - OnPlane(pathPoints[segmentIndex + 1])).sqrMagnitude < WaypointRadius * WaypointRadius)
            segmentIndex++;

        if (segmentIndex >= pathPoints.Count - 1)
        {
            isFollowingPath = false;
            roverController.StopAutonomous();
            Debug.Log("Rover reached A* destination!", this);
            return;
        }

        var start = OnPlane(pathPoints[segmentIndex]);
        var segment = OnPlane(pathPoints[segmentIndex + 1]) - start;
        float length = segment.magnitude;
        var direction = segment / length;
        float progress = Mathf.Clamp(Vector3.Dot(position - start, direction), 0, length);
        var target = start + direction * Mathf.Min(progress + LookAheadMeters, length);
        var command = (target - position).normalized;
        roverController.SetAutonomousInput(
            AutonomousThrottle * Vector3.Dot(command, OnPlane(rover.forward).normalized),
            AutonomousThrottle * Vector3.Dot(command, OnPlane(rover.right).normalized), 0f);
    }

    [ContextMenu("Check Navigation Progress")]
    public void CheckNavigationProgress()
    {
        if (roverController == null || pathPoints.Count < 2)
        {
            Debug.LogWarning("No rover or valid path.", this);
            return;
        }
        var next = pathPoints[Mathf.Min(segmentIndex + 1, pathPoints.Count - 1)];
        float distance = (OnPlane(next) - OnPlane(roverController.transform.position)).magnitude;
        Debug.Log($"Segment {segmentIndex}/{pathPoints.Count - 1}. Next waypoint {distance:F2} m away. Active: {isFollowingPath}.", this);
    }

    void OnDisable()
    {
        if (isFollowingPath && roverController != null) roverController.ResumeManualControl();
        isFollowingPath = false;
    }

    static Vector3 OnPlane(Vector3 point) => new Vector3(point.x, 0f, point.z);
}
