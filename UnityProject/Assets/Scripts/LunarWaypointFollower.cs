using UnityEngine;
using System.Collections.Generic;
using CesiumForUnity;

public class LunarWaypointFollower : MonoBehaviour
{
    public MecanumRoverController roverController;
    public CesiumGeoreference moonGeoreference;

    private List <Vector3> pathPoints = new List<Vector3>();
    public IReadOnlyList<Vector3> PathPoints => pathPoints;
    private int segmentIndex = 0;
    private bool isFollowingPath = false;
    private bool parkingAlignmentPending = false;

    public bool HasPath => pathPoints.Count >= 2;
    public bool IsFollowingPath => isFollowingPath;

    public bool ReachedDestination { get; private set; } = false;


private bool navigationPaused = false;

public bool PauseNavigation()
{
    if (!isFollowingPath || roverController == null)
        return false;

    isFollowingPath = false;
    navigationPaused = true;

    roverController.ResumeManualControl();

    Debug.Log("A* navigation paused!");
    return true;
}



public bool ResumeNavigation()
{
    if (!navigationPaused || !HasPath ||
        roverController == null || ReachedDestination)
        return false;

    Vector3 roverPosition = roverController.transform.position;

    float closestDistance = float.MaxValue;
    int closestSegmentIndex = -1;

    // Find the closest remaining path segment.
    for (int i = segmentIndex; i < pathPoints.Count - 1; i++)
    {
        Vector3 closestPoint = GetClosestPointOnSegment(
            roverPosition,
            pathPoints[i],
            pathPoints[i + 1]
        );

        Vector3 offset = roverPosition - closestPoint;
        offset.y = 0f;

        float distance = offset.magnitude;

        if (distance < closestDistance)
        {
            closestDistance = distance;
            closestSegmentIndex = i;
        }
    }

    // Too far away: MissionController will regenerate A*.
    if (closestSegmentIndex < 0 || closestDistance > 5f)
    {
        Debug.Log(
            "Rover is " + closestDistance +
            "m from A* path. Replanning required."
        );

        return false;
    }

    // Rejoin the closest remaining segment.
    segmentIndex = closestSegmentIndex;

    navigationPaused = false;
    isFollowingPath = true;

    roverController.StopAutonomous();

    Debug.Log(
        "A* navigation resumed at segment " + segmentIndex
    );

    return true;
}





public void ResetNavigation()
{
    
    isFollowingPath = false;
    navigationPaused = false;
    parkingAlignmentPending = false;

    
    ReachedDestination = false;
    segmentIndex = 0;

    
    pathPoints.Clear();

    LunarPathVisualizer visualizer = GetComponent<LunarPathVisualizer>();

    if(visualizer != null)
        {
            visualizer.DrawPath(null);
        }

    if (roverController != null)
    {
        roverController.StopAutonomous();
        roverController.ResumeManualControl();
    }

    Debug.Log("A* navigation reset!");
}



    public void SetPath(List<LunarNode> path)
    {
        pathPoints.Clear();
        segmentIndex = 0;
        ReachedDestination = false;
        parkingAlignmentPending = false;

        if(path == null || path.Count < 2 || moonGeoreference == null)
        {
            return;
        }

    foreach (LunarNode node in path)
        {
            var moonPosition =
                moonGeoreference.ellipsoid.LongitudeLatitudeHeightToCenteredFixed(node.position);

            var localPosition = 
                moonGeoreference.TransformEarthCenteredEarthFixedPositionToUnity(moonPosition);

             Vector3 worldPosition =
             moonGeoreference.transform.TransformPoint(
                  new Vector3(
                    (float)localPosition.x,
                    (float)localPosition.y,
                    (float)localPosition.z
        )
    );

            pathPoints.Add(worldPosition);


        }

        Debug.Log("Rover received " + pathPoints.Count + " A* path points ");

        if (roverController != null)
{
    float startDistance = Vector3.Distance(
        roverController.transform.position,
        pathPoints[0]
    );

    Debug.Log("Rover distance from A* start: " + startDistance + " meters");
}
else
{
    Debug.LogError("Rover controller reference is missing!");
}



    }

public void SetParkingPath(Transform entrancePoint, Transform parkingPoint)
{
    if (roverController == null ||
        entrancePoint == null ||
        parkingPoint == null)
    {
        Debug.LogWarning("Parking navigation references are missing!");
        return;
    }

    isFollowingPath = false;
    navigationPaused = false;
    ReachedDestination = false;
    segmentIndex = 0;
    parkingAlignmentPending = true;

    pathPoints.Clear();

    
    pathPoints.Add(roverController.transform.position);

    
    pathPoints.Add(entrancePoint.position);

    
    pathPoints.Add(parkingPoint.position);

    Debug.Log("Home Base parking path initialized!");
}





[ContextMenu("Place Rover At Path Start")]
public void PlaceRoverAtPathStart()
{
    if (!Application.isPlaying)
    {
        Debug.LogWarning("Only reposition the rover during Play Mode.");
        return;
    }

    if (roverController == null || moonGeoreference == null || pathPoints.Count < 2)
    {
        Debug.LogError("Rover, Moon Georeference, or A* path is missing!");
        return;
    }

    Rigidbody rb = roverController.GetComponent<Rigidbody>();

    if (rb == null)
    {
        Debug.LogError("Rover Rigidbody not found!");
        return;
    }

    Vector3 startPosition = pathPoints[0] + Vector3.up * 10f;

    rb.linearVelocity = Vector3.zero;
    rb.angularVelocity = Vector3.zero;
    rb.position = startPosition;

    Debug.Log("Rover repositioned to A* path start!");
}


[ContextMenu("Start Following A* Path")]
public void StartFollowingPath()
{
    if (!Application.isPlaying || roverController == null || pathPoints.Count < 2)
    {
        Debug.LogWarning("Cannot start navigation. Check rover and A* path.");
        return;
    }

    Vector3 offset = pathPoints[0] - roverController.transform.position;

    offset.y = 0f;

    if (offset.magnitude > 5f)
    {
        Debug.LogWarning("Rover is too far from the A* path start!");
        return;
    }

    segmentIndex = 0;
    isFollowingPath = true;
    navigationPaused = false;
    ReachedDestination = false;
    

    roverController.StopAutonomous();

    Debug.Log("A* navigation initialized!");
}


[ContextMenu("Return Along A* Path")]
public void ReturnAlongPath()
{
    if (!Application.isPlaying || roverController == null || !HasPath)
    {
        Debug.LogWarning("Cannot return: rover or A* path is missing!");
        return;
    }

    if (isFollowingPath || !ReachedDestination)
    {
        Debug.LogWarning("Rover must finish its journey before returning!");
        return;
    }

    
    Vector3 roverPosition = roverController.transform.position;
    Vector3 destination = pathPoints[pathPoints.Count - 1];

    roverPosition.y = 0f;
    destination.y = 0f;

    if (Vector3.Distance(roverPosition, destination) > 5f)
    {
        Debug.LogWarning("Rover is too far from the return route!");
        return;
    }

    
    pathPoints.Reverse();

    
    StartFollowingPath();

    if (IsFollowingPath)
    {
        Debug.Log("Rover returning to base!");
    }
    else
    {
        pathPoints.Reverse();
    }
}




private Vector3 GetClosestPointOnSegment(Vector3 roverPosition, Vector3 start, Vector3 end)
{
    
    roverPosition.y = 0f;
    start.y = 0f;
    end.y = 0f;

    
    Vector3 segment = end - start;

    if (segment.sqrMagnitude < 0.0001f)
    {
        return start;
    }

    
    float t = Vector3.Dot(roverPosition - start, segment) / segment.sqrMagnitude;

    t = Mathf.Clamp01(t);

    return start + segment * t;
}


void FixedUpdate()
{
    if (!isFollowingPath || roverController == null || pathPoints.Count < 2)
    {
        return;
    }

    
    Vector3 roverPosition = roverController.transform.position;
    Vector3 start = pathPoints[segmentIndex];
    Vector3 end = pathPoints[segmentIndex + 1];

    
    roverPosition.y = 0f;
    start.y = 0f;
    end.y = 0f;

    // Align the rover before entering the Home Base.
if (parkingAlignmentPending && segmentIndex == 1)
{
    Vector3 entranceDirection = end - start;

    Vector3 alignmentForward = roverController.transform.forward;
alignmentForward.y = 0f;

    if (entranceDirection.sqrMagnitude > 0.001f &&
        alignmentForward.sqrMagnitude > 0.001f)
    {
        float angle = Vector3.SignedAngle(
           alignmentForward.normalized,
            entranceDirection.normalized,
            Vector3.up
        );

        // Rotate in place until facing into the hangar.
        if (Mathf.Abs(angle) > 6f)
        {
            float turn = Mathf.Clamp(
                angle / 40f,
                -0.45f,
                0.45f
            );

            roverController.SetAutonomousInput(0f, 0f, turn);
            return;
        }
    }

    
    parkingAlignmentPending = false;
    roverController.StopAutonomous();
    Debug.Log("Home Base entrance alignment complete!");
    return;
}

    
    if (Vector3.Distance(roverPosition, end) < 1.0f)
    {
        segmentIndex++;

        
        if (segmentIndex >= pathPoints.Count - 1)
        {
            isFollowingPath = false;
            ReachedDestination = true;
            roverController.StopAutonomous();
            Debug.Log("Rover reached A* destination!");
        }

        return;
    }

    Vector3 segment = end - start;

    if (segment.sqrMagnitude < 0.0001f)
    {
        segmentIndex++;
        return;
    }

    Vector3 direction = segment.normalized;

    
    Vector3 closestPoint =
        GetClosestPointOnSegment(roverPosition, start, end);

    
    float progress = Vector3.Dot(closestPoint - start, direction);

    Vector3 targetPoint = start + direction *
        Mathf.Min(progress + 0.75f, segment.magnitude);

    
    Vector3 correction = targetPoint - roverPosition;

    if (correction.sqrMagnitude < 0.0001f)
    {
        roverController.StopAutonomous();
        return;
    }

    Vector3 desiredDirection = correction.normalized;

    
    Vector3 roverForward = roverController.transform.forward;
    Vector3 roverRight = roverController.transform.right;

    roverForward.y = 0f;
    roverRight.y = 0f;

    float forward = Vector3.Dot(
        desiredDirection, roverForward.normalized);

    float sideways = Vector3.Dot(
        desiredDirection, roverRight.normalized);

    
    
float headingError = Vector3.SignedAngle(
    roverForward.normalized,
    desiredDirection,
    Vector3.up
);


float turnInput = Mathf.Clamp(
    headingError / 40f,
    -0.6f,
    0.6f
);


float forwardInput = Mathf.Max(0f, forward) * 0.2f;
float sidewaysInput = sideways * 0.05f;

float alignment = Mathf.InverseLerp(
    70f,
    10f,
    Mathf.Abs(headingError)
);

alignment = Mathf.SmoothStep(0f, 1f, alignment);

forwardInput *= alignment;
sidewaysInput *= alignment;


roverController.SetAutonomousInput(
    forwardInput,
    sidewaysInput,
    turnInput
);

}



[ContextMenu("Check Navigation Progress")]
public void CheckNavigationProgress()
{
    if (roverController == null || pathPoints.Count < 2)
    {
        Debug.LogWarning("No rover or valid path!");
        return;
    }

    Vector3 roverPosition = roverController.transform.position;
    Vector3 nextPoint = pathPoints[
        Mathf.Min(segmentIndex + 1, pathPoints.Count - 1)
    ];

    Vector3 difference = nextPoint - roverPosition;
    difference.y = 0f;

    Debug.Log("Current Segment: " + segmentIndex);
    Debug.Log("Total Segments: " + (pathPoints.Count - 1));
    Debug.Log("Distance to Next Waypoint: " + difference.magnitude);
    Debug.Log("Navigation Active: " + isFollowingPath);
}




}
