using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MissionController : MonoBehaviour
{
    public UnityBridgeClient bridgeClient;
    public LunarWaypointFollower waypointFollower;
    public LunarTerrainSampler terrainSampler;
    public Transform homeBaseParkingPoint;
    public bool useLocalSimulation = false;
    private bool localReturnStarted = false;
    private bool localHomeParkingStarted = false;
    private Transform activeMissionTarget;
    private Vector3 activeMissionStartPosition;
    private bool isReplanning = false;
    private Transform returnReplanTarget;
    public Color completedTaskColor = new Color32(65, 155, 255, 255);
    private readonly List<string> assignedMissionTasks = new List<string>();
    private readonly List<string> assignedDestinations = new List<string>();
    private int completedTaskCount;
    public bool[] Selection { get; } = new bool[4];
    public string TaskList { get; private set; }
    public string Route { get; private set; }
    public string Status { get; private set; }
    public float Fraction { get; private set; }
    private bool awaitingAcknowledgment;
    private float acknowledgmentDeadline;
    private string pendingMissionId;
    private string validatedMissionId;
    private int submittedGeneration;
    private bool submitted;
    private string localStatus;

private Transform GetReturnReplanTarget()
{
    if (returnReplanTarget == null)
    {
        GameObject marker = new GameObject("MissionStartReplanTarget");

        marker.transform.SetParent(transform, true);

        returnReplanTarget = marker.transform;
    }

    returnReplanTarget.position = activeMissionStartPosition;

    return returnReplanTarget;
}


private async System.Threading.Tasks.Task ReplanLocalNavigationAsync()
{
    if (isReplanning || terrainSampler == null ||
        waypointFollower == null ||
        State != MissionState.Paused)
        return;

    // Determine whether we're traveling outward or returning.
    Transform destination = localReturnStarted
        ? GetReturnReplanTarget()
        : activeMissionTarget;

    if (destination == null)
    {
        SetStatus("Replanning destination is missing");
        return;
    }

    isReplanning = true;
    SetStatus("Regenerating A* path...");

    try
    {
        
        waypointFollower.SetPath(null);

        
        await terrainSampler.GeneratePathToTargetAsync(destination);

        
        if (State != MissionState.Paused)
            return;

        if (!waypointFollower.HasPath)
        {
            SetStatus("No valid regenerated A* path");
            return;
        }

        waypointFollower.StartFollowingPath();

        if (!waypointFollower.IsFollowingPath)
        {
            SetStatus("Could not restart navigation");
            return;
        }

        State = MissionState.Running;

        SetStatus(localReturnStarted
            ? "Returning to mission start (local A*)"
            : "In progress (local A* simulation)");
    }
    catch (System.Exception ex)
    {
        Debug.LogException(ex);

        if (State == MissionState.Paused)
            SetStatus("A* path regeneration failed");
    }
    finally
    {
        isReplanning = false;
    }
}



public bool CanAssign =>
    (useLocalSimulation
        ? (Selection[0] || Selection[1] || Selection[2])
        : selectedTasks.Count > 0) &&
    !awaitingAcknowledgment &&
    State != MissionState.Running &&
    State != MissionState.Paused;



    public void SelectTask(int index, bool value)
{
    if (index < 0 || index >= Selection.Length)
        return;

    if (useLocalSimulation && index < 3 && value)
    {
        // Only one destination can be selected.
        for (int i = 0; i < 3; i++)
        {
            Selection[i] = (i == index);
        }

        selectedDestination = (MissionDestination)index;

        if (index == 2)
{
    Selection[3] = false;
}
    }
    else
{
    if (useLocalSimulation && index == 3 && value && Selection[2])
        return;

    Selection[index] = value;
}

    UpdateAssignedTasks();
}

public enum MissionDestination
{
    WaterStation,
    ChargingStation,
    HomeBase
}

public MissionDestination selectedDestination = MissionDestination.WaterStation;


    private readonly List<string> selectedTasks =
        new List<string>();

    [Serializable]
    public class MissionWaypoint
    {
        public float x;
        public float z;

        public MissionWaypoint(float x, float z)
        {
            this.x = x;
            this.z = z;
        }
    }

    [Serializable]
    public class MissionRequest
    {
        public string type = "mission_start";
        public string schema_version = "1.0";
        public string mission_id;
        public string mission_name = "fetch_water";
        public string coordinate_frame = "unity_world";
        public MissionWaypoint[] waypoints;
    }

    [Serializable]
    public class MissionAcknowledgment
    {
        public bool accepted;
        public bool physical_execution_enabled;
        public string error;
        public MissionDetails mission;
    }

    [Serializable]
    public class MissionDetails
    {
        public string mission_id;
        public string status;
        public bool execution_enabled;
    }

    public Transform rover;
    public Rigidbody roverRigidbody;
    private Vector3 startingPosition;
    private Quaternion startingRotation;
    private bool startingPositionSaved;
    private RoverTelemetryMotion telemetryMotion;
    private bool playbackHeldByReset;

    void FixedUpdate()
    {
        // Capture the terrain-adjusted spawn before the first physics step.
        if (!startingPositionSaved && roverRigidbody != null && !roverRigidbody.isKinematic)
        {
            startingPosition = roverRigidbody.position;
            startingRotation = roverRigidbody.rotation;
            startingPositionSaved = true;
        }
    }

    void Start()
    {
        if (roverRigidbody != null && !roverRigidbody.isKinematic)
        {
            startingPosition = roverRigidbody.position;
            startingRotation = roverRigidbody.rotation;
            startingPositionSaved = true;
        }
        else if (roverRigidbody == null && rover != null)
        {
            startingPosition = rover.position;
            startingRotation = rover.rotation;
            startingPositionSaved = true;
        }

        if (roverRigidbody != null) telemetryMotion = roverRigidbody.GetComponent<RoverTelemetryMotion>();

        if (bridgeClient != null) bridgeClient.OnMissionAcknowledgment += HandleMissionAcknowledgment;
        UpdateAssignedTasks(); RefreshRouteProgress();
    }
    void UpdateAssignedTasks()
    {
        selectedTasks.Clear();
        
string[] names = useLocalSimulation
    ? new[]
    {
        "Navigate to Water Station",
        "Navigate to Charging Station",
        "Navigate to Home Base",
        "Return to Base"
    }
    : new[]
    {
        "Find Water",
        "Collect Water",
        "Deposit Water at Tank",
        "Return to Base"
    };

        for (int i = 0; i < 4; i++) if (Selection[i]) selectedTasks.Add(names[i]);
        TaskList = selectedTasks.Count == 0 ? "No tasks selected" : "";
        for (int i = 0; i < selectedTasks.Count; i++) TaskList += $"{i + 1:00} {selectedTasks[i]}\n";
    }
    private MissionWaypoint[] GetMissionWaypoints()
    {
        // Temporary route until A* integration is ready.
        return new MissionWaypoint[]
        {
            new MissionWaypoint(0f, 0f),
            new MissionWaypoint(0f, 10f),
            new MissionWaypoint(10f, 10f),
            new MissionWaypoint(10f, 30f)
        };
    }

    public async void AssignMission()
    {
        // Refresh the selected tasks before submission.
        UpdateAssignedTasks();

        if (!CanAssign)
    return;

        State = MissionState.Standby;
        assignedMissionTasks.Clear();
        assignedMissionTasks.AddRange(selectedTasks);
        assignedDestinations.Clear();
        foreach (string task in assignedMissionTasks)
        {
            switch (task)
    {
        // Local A* navigation destinations
        case "Navigate to Water Station":
            assignedDestinations.Add("Water Station");
            break;

        case "Navigate to Charging Station":
            assignedDestinations.Add("Charging Station");
            break;

        case "Navigate to Home Base":
            assignedDestinations.Add("Home Base");
            break;

        // Original UnityBridge mission tasks
        case "Find Water":
            assignedDestinations.Add("Water Search Area");
            break;

        case "Collect Water":
            assignedDestinations.Add("Water Collection Site");
            break;

        case "Deposit Water at Tank":
            assignedDestinations.Add("Water Tank");
            break;

        
        case "Return to Base":
            assignedDestinations.Add(
            useLocalSimulation ? "Mission Start" : "Base Camp"
    );
    break;

    }
        }
        completedTaskCount = 0;
        localReturnStarted = false;
        localHomeParkingStarted = false;
        validatedMissionId = null;
        RefreshRouteProgress();

        
if (useLocalSimulation)
{
    if (terrainSampler == null || waypointFollower == null)
    {
        State = MissionState.Standby;
        SetStatus("Terrain sampler or waypoint follower missing");
        return;
    }

    if (waypointFollower.IsFollowingPath)
    {
        Debug.LogWarning("Rover is already navigating!");
        return;
    }

    
    waypointFollower.SetPath(null);

    State = MissionState.Running;
    SetStatus("Generating A* path to selected destination...");

    try
    {
        

Transform targetStation = null;

switch (selectedDestination)
{
    case MissionDestination.WaterStation:
        targetStation = terrainSampler.waterCollectionPoint;
        break;

    case MissionDestination.ChargingStation:
        targetStation = terrainSampler.chargingStationPoint;
        break;

    case MissionDestination.HomeBase:
        targetStation = terrainSampler.homeBasePoint;
        break;
}


if (targetStation == null)
{
    State = MissionState.Standby;
    SetStatus("Selected destination is not assigned");
    return;
}


if (terrainSampler.roverTransform == null)
{
    State = MissionState.Standby;
    SetStatus("Rover Transform is missing");
    return;
}

activeMissionTarget = targetStation;
activeMissionStartPosition = terrainSampler.roverTransform.position;

await terrainSampler.GeneratePathToTargetAsync(targetStation);


    }
    catch (System.Exception ex)
    {
        Debug.LogException(ex);
        State = MissionState.Standby;
        SetStatus("A* path generation failed");
        return;
    }

    if (!waypointFollower.HasPath)
    {
        State = MissionState.Standby;
        SetStatus("No valid A* path to selected station");
        return;
    }

    waypointFollower.StartFollowingPath();

    if (!waypointFollower.IsFollowingPath)
    {
        State = MissionState.Standby;
        SetStatus("Could not start A* navigation");
        return;
    }

    SetStatus("In progress (local A* simulation)");
    return;
}




        if (bridgeClient == null ||
            !bridgeClient.TelemetryActive)
        {
            PauseLocalMission();
            SetStatus("Bridge unavailable");
            return;
        }

        // Only allow recorded-data validation.
        if (bridgeClient.isLive ||
            bridgeClient.physicalExecutionEnabled ||
            bridgeClient.telemetrySource != "recorded")
        {
            SetStatus("Test mode required");
            return;
        }

        pendingMissionId =
            "fetch_water_" + Guid.NewGuid().ToString("N");

        submittedGeneration =
            bridgeClient.connectionGeneration;

        submitted = true;
        validatedMissionId = null;
        localStatus = null;

        MissionRequest mission = new MissionRequest
        {
            mission_id = pendingMissionId,

            waypoints = GetMissionWaypoints()
        };

        awaitingAcknowledgment = true;

        acknowledgmentDeadline =
            Time.realtimeSinceStartup + 10f;

        UpdateAssignedTasks();

        SetStatus("Awaiting acknowledgment");

        string json = JsonUtility.ToJson(mission);

        Debug.Log("[Mission Planning] Sending: " + json);

        await bridgeClient.SendMessageToBridge(json);
    }

    // Call from the simulated mission controller when a task actually finishes.
    public enum MissionState { Standby, Assigned, Running, Paused, Completed }
    public MissionState State { get; private set; }
    private bool Ready => validatedMissionId != null && bridgeClient != null &&
        bridgeClient.TelemetryActive && !bridgeClient.isLive &&
        !bridgeClient.physicalExecutionEnabled && bridgeClient.telemetrySource == "recorded" &&
        bridgeClient.connectionGeneration == submittedGeneration;

    

public bool ResumeLocalMission()
{
    if (State != MissionState.Paused)
        return false;

    if (useLocalSimulation)
    {
        if (waypointFollower == null || isReplanning)
            return false;

        
        if (waypointFollower.ResumeNavigation())
        {
            State = MissionState.Running;
            SetStatus("In progress (local A* simulation)");
            return true;
        }

        
        if (terrainSampler == null)
        {
            SetStatus("Terrain sampler is missing");
            return false;
        }

       if (localHomeParkingStarted)
{
    SetStatus("Too far from parking path. Move closer before resuming.");
    return false;
}

_ = ReplanLocalNavigationAsync();

return true;
    }

    
    if (!Ready)
        return false;

    State = MissionState.Running;
    return true;
}



    
public void PauseLocalMission()
{
    if (State != MissionState.Running)
        return;

    if (useLocalSimulation)
    {
        if (waypointFollower == null ||
            !waypointFollower.PauseNavigation())
            return;

        State = MissionState.Paused;
        SetStatus("Paused (local A*)");
        return;
    }

    // Preserve the original telemetry mission behavior.
    State = MissionState.Paused;
}


    public void ResetLocalMission()
    {

        
        if (useLocalSimulation && waypointFollower != null)
        {
         waypointFollower.ResetNavigation();
         localReturnStarted = false;
         localHomeParkingStarted= false;
        }


        if (telemetryMotion != null && telemetryMotion.movementMode == RoverTelemetryMotion.MovementMode.RecordedPlayback)
        {
            telemetryMotion.HoldAfterReset();
            playbackHeldByReset = true;
        }
        if (startingPositionSaved)
        {
            if (roverRigidbody != null)
            {
                if (!roverRigidbody.isKinematic)
                {
                    roverRigidbody.linearVelocity = Vector3.zero;
                    roverRigidbody.angularVelocity = Vector3.zero;
                }
                roverRigidbody.position = startingPosition;
                roverRigidbody.rotation = startingRotation;
                Physics.SyncTransforms();
            }
            else if (rover != null) rover.SetPositionAndRotation(startingPosition, startingRotation);
        }
        else Debug.LogWarning("[RoverStatusUI] Spawn not ready; position reset skipped.");
        State = MissionState.Standby;
        activeMissionTarget = null;
        awaitingAcknowledgment = false;
        validatedMissionId = null;
        pendingMissionId = null;
        submitted = false;
        localStatus = "No mission assigned";
        acknowledgmentDeadline = 0f;
        Array.Clear(Selection, 0, Selection.Length);
        assignedMissionTasks.Clear();
        assignedDestinations.Clear();
        ResetTaskProgress();
        UpdateAssignedTasks();
        SetStatus(localStatus);
    }

    [ContextMenu("Test Complete Next Task")]
    private void TestCompleteNextTask()
    {
        if (Application.isPlaying && completedTaskCount < assignedMissionTasks.Count)
            MarkTaskDone(assignedMissionTasks[completedTaskCount]);
    }



private bool CompleteLocalTask(string taskName)
{
    if (!useLocalSimulation || State != MissionState.Running)
        return false;

    if (completedTaskCount >= assignedMissionTasks.Count)
        return false;

    // Only complete the next task in the mission.
    if (assignedMissionTasks[completedTaskCount] != taskName)
        return false;

    completedTaskCount++;

    // Automatically updates the progress percentage
    // and highlights completed tasks.
    RefreshRouteProgress();

    Debug.Log("Local mission task completed: " + taskName);

    return true;
}


    public void MarkTaskDone(string taskName)
    {
        if (State != MissionState.Running || !Ready || validatedMissionId == null || bridgeClient == null ||
            !bridgeClient.TelemetryActive || bridgeClient.isLive ||
            bridgeClient.physicalExecutionEnabled ||
            bridgeClient.connectionGeneration != submittedGeneration ||
            completedTaskCount >= assignedMissionTasks.Count ||
            assignedMissionTasks[completedTaskCount] != taskName)
            return;

        completedTaskCount++;
        if (completedTaskCount == assignedMissionTasks.Count) State = MissionState.Completed;
        RefreshRouteProgress();
    }

    // Inspector-callable methods for simulation events.
    public void FindWaterDone() => MarkTaskDone("Find Water");
    public void CollectWaterDone() => MarkTaskDone("Collect Water");
    public void DepositWaterDone() => MarkTaskDone("Deposit Water at Tank");
    public void ReturnToBaseDone() => MarkTaskDone("Return to Base");

    public void ResetTaskProgress()
    {
        completedTaskCount = 0;
        RefreshRouteProgress();
    }

    private void RefreshRouteProgress()
    {
        
        string route = assignedDestinations.Count == 0
            ? "No route assigned"
            : (useLocalSimulation ? "Mission Start" : "Base Camp");

        string color = ColorUtility.ToHtmlStringRGB(completedTaskColor);
        for (int i = 0; i < assignedDestinations.Count; i++)
        {
            string destination = assignedDestinations[i];
            if (i < completedTaskCount)
                destination = $"<color=#{color}>{destination}</color>";
            route += "\n    ↓\n" + destination;
        }
        Route = route;
        Fraction = assignedMissionTasks.Count == 0 ? 0f : (float)completedTaskCount / assignedMissionTasks.Count;
    }
    private void SetStatus(string status) { Status = status; }
    void Update()
    {
        if (playbackHeldByReset && State == MissionState.Running) { if (telemetryMotion != null) telemetryMotion.ReleaseResetHold(); playbackHeldByReset = false; }
        // Keep task selection independent of bridge status.
        UpdateAssignedTasks();

        
if (useLocalSimulation)
{
    if (State == MissionState.Running && waypointFollower != null)
    {
        if (waypointFollower.ReachedDestination)
        {   

            


            if (!localReturnStarted)
    {
        CompleteLocalTask(assignedMissionTasks[0]);
    }

            if (!localReturnStarted &&
                assignedMissionTasks.Contains("Return to Base"))
            {
                // Outbound journey finished. Start the return trip.
                waypointFollower.ReturnAlongPath();

                if (waypointFollower.IsFollowingPath)
                {
                    localReturnStarted = true;
                    SetStatus("Returning to base (local A*)");
                }
                else
                {
                    State = MissionState.Paused;
                    SetStatus("Return could not start");
                }
            }
            else
            {
                 // Mark Return to Base complete when the rover arrives home.
    if (localReturnStarted)
    {
        CompleteLocalTask("Return to Base");
    }

    State = MissionState.Completed;

    SetStatus(localReturnStarted
        ? "Returned to base (local A*)"
        : "Arrived at destination (local A*)");
            }
        }

        else if (waypointFollower.IsFollowingPath)
{
    SetStatus(localHomeParkingStarted
        ? "Parking inside Home Base"
        : localReturnStarted
            ? "Returning to base (local A*)"
            : "In progress (local A* simulation)");
}
    }

    return;
}


        // Handle connection loss.
        if (bridgeClient == null ||
            !bridgeClient.TelemetryActive)
        {
            if (awaitingAcknowledgment)
            {
                awaitingAcknowledgment = false;

                localStatus =
                    "Submission interrupted - reassign mission";

                UpdateAssignedTasks();
            }

            PauseLocalMission();
            SetStatus("Bridge unavailable");
            return;
        }

        // Detect bridge reconnection.
        if (submitted &&
            submittedGeneration !=
            bridgeClient.connectionGeneration)
        {
            submitted = false;
            awaitingAcknowledgment = false;
            validatedMissionId = null;
            State = MissionState.Standby;
            ResetTaskProgress();

            localStatus =
                "Mission state reset - reassign mission";

            UpdateAssignedTasks();
        }

        // Handle acknowledgment timeout.
        if (awaitingAcknowledgment)
        {
            if (Time.realtimeSinceStartup <
                acknowledgmentDeadline)
            {
                SetStatus("Awaiting acknowledgment");
                return;
            }

            awaitingAcknowledgment = false;
            localStatus = "Acknowledgment timeout";

            UpdateAssignedTasks();
        }

        if (State == MissionState.Running && !Ready) PauseLocalMission();

        // Synchronize mission status.
        if (validatedMissionId != null &&
            bridgeClient.missionId == validatedMissionId &&
            bridgeClient.missionStatus == "validated" &&
            bridgeClient.missionSource == "mock")
        {
            SetStatus(
                bridgeClient.physicalExecutionEnabled ||
                bridgeClient.isLive
                    ? "Test mode required"
                    : State == MissionState.Running ? "In progress (simulation)"
                    : State == MissionState.Paused ? "Paused"
                    : State == MissionState.Completed ? "Completed (simulation)"
                    : "Validated - Execution disabled");
        }
        else if (localStatus != null)
        {
            SetStatus(localStatus);
        }
        else if (validatedMissionId != null)
        {
            SetStatus("Awaiting mission telemetry");
        }
        else if (bridgeClient.missionStatus == "idle")
        {
            SetStatus("No mission assigned");
        }
        else
        {
            SetStatus("Mission status unavailable");
        }
    }

    private void HandleMissionAcknowledgment(string json)
    {
        if (!awaitingAcknowledgment ||
            bridgeClient.connectionGeneration !=
            submittedGeneration)
        {
            return;
        }

        MissionAcknowledgment ack;

        try
        {
            ack =
                JsonUtility.FromJson<MissionAcknowledgment>(
                    json);
        }
        catch (Exception e)
        {
            Debug.LogWarning(
                "[Mission Planning] Invalid acknowledgment: " +
                e.Message);

            return;
        }

        if (ack == null)
            return;

        if (ack.accepted &&
            (ack.mission == null ||
             ack.mission.mission_id != pendingMissionId))
        {
            return;
        }

        awaitingAcknowledgment = false;

        // Handle rejected missions.
        if (!ack.accepted)
        {
            localStatus = "Mission rejected";

            Debug.LogWarning(
                "[Mission Planning] Rejected: " + ack.error);
        }
        else if (ack.physical_execution_enabled ||
                 ack.mission.execution_enabled)
        {
            localStatus = "Unexpected execution mode";
        }
        else
        {
            validatedMissionId = ack.mission.mission_id;
            State = Ready ? MissionState.Running : MissionState.Standby;
            localStatus = Ready ? null : "Test mode required - reassign mission";
        }

        Debug.Log("[Mission Planning] Response: " + json);

        SetStatus(
            localStatus ?? "Awaiting mission telemetry");

        UpdateAssignedTasks();
    }

    private void OnDestroy()
    {
        if (bridgeClient != null)
        {
            bridgeClient.OnMissionAcknowledgment -=
                HandleMissionAcknowledgment;
        }
    }
}
