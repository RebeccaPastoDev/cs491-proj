using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CombinedDemoMissionPlanningUI : MonoBehaviour
{
    [Header("Task Toggles")]
    public Toggle findWaterToggle;
    public Toggle collectWaterToggle;
    public Toggle depositWaterToggle;
    public Toggle returnToBaseToggle;

    [Header("Planning UI")]
    public TMP_Text assignedTasksText;
    public Button assignMissionButton;

    [Header("Progress UI")]
    public TMP_Text routeOverviewText;
    public TMP_Text progressText;

    [Header("Navigation")]
    public CombinedDemoSwitchHUDPage pageSwitcher;

    [Header("Terrain Route Planning")]
    public LunarMissionRoutePlanner terrainPlanner;
    [Header("Local ROS Simulation")]
    [SerializeField] private bool submitRouteToSimulation;
    private UnityBridgeClient simulationBridge;
    private string simulationMissionId;
    private string routeSummary;
    private int simulationGeneration;
    private float acknowledgmentDeadline;

    private bool planning;
    private int taskRevision;

    private readonly List<string> selectedTasks = new List<string>();

    void OnEnable()
    {
        if (terrainPlanner == null)
            terrainPlanner = GetComponent<LunarMissionRoutePlanner>() ?? gameObject.AddComponent<LunarMissionRoutePlanner>();
        terrainPlanner.ResolveSceneReferences();
        if (submitRouteToSimulation)
        {
            simulationBridge = GetComponent<UnityBridgeClient>() ?? gameObject.AddComponent<UnityBridgeClient>();
            simulationBridge.OnMissionAcknowledgment += OnSimulationAcknowledgment;
            simulationBridge.OnTelemetryReceived += OnSimulationTelemetry;
        }

        if (!ControlsAvailable) return;
        findWaterToggle.onValueChanged.AddListener(TaskSelectionChanged);
        collectWaterToggle.onValueChanged.AddListener(TaskSelectionChanged);
        depositWaterToggle.onValueChanged.AddListener(TaskSelectionChanged);
        returnToBaseToggle.onValueChanged.AddListener(TaskSelectionChanged);
        assignMissionButton.onClick.AddListener(AssignMission);
        UpdateAssignedTasks();
    }

    void OnDisable()
    {
        if (simulationBridge != null)
        {
            simulationBridge.OnMissionAcknowledgment -= OnSimulationAcknowledgment;
            simulationBridge.OnTelemetryReceived -= OnSimulationTelemetry;
        }
        simulationMissionId = null;
        if (!ControlsAvailable) return;
        findWaterToggle.onValueChanged.RemoveListener(TaskSelectionChanged);
        collectWaterToggle.onValueChanged.RemoveListener(TaskSelectionChanged);
        depositWaterToggle.onValueChanged.RemoveListener(TaskSelectionChanged);
        returnToBaseToggle.onValueChanged.RemoveListener(TaskSelectionChanged);
        assignMissionButton.onClick.RemoveListener(AssignMission);
    }

    bool ControlsAvailable => findWaterToggle != null && collectWaterToggle != null &&
        depositWaterToggle != null && returnToBaseToggle != null &&
        assignMissionButton != null && assignedTasksText != null;

    void TaskSelectionChanged(bool _) => UpdateAssignedTasks();

    void UpdateAssignedTasks()
    {
        taskRevision++;
        simulationMissionId = null;
        if (planning && terrainPlanner != null) terrainPlanner.ClearRoute();
        if (progressText != null) progressText.text = "Selection changed. Assign to plan a route.";
        selectedTasks.Clear();

        // Add selected tasks in mission order
        if (findWaterToggle.isOn)
            selectedTasks.Add("Go to Water Tank");

        if (collectWaterToggle.isOn)
            selectedTasks.Add("Collect Water");

        if (depositWaterToggle.isOn)
            selectedTasks.Add("Deposit Water at Tank");

        if (returnToBaseToggle.isOn)
            selectedTasks.Add("Return to Base");

        // Update Planning page
        if (selectedTasks.Count == 0)
        {
            assignedTasksText.text = "No tasks selected";
        }
        else
        {
            assignedTasksText.text = "";

            for (int i = 0; i < selectedTasks.Count; i++)
            {
                assignedTasksText.text +=
                    $"{i + 1:00} {selectedTasks[i]}\n";
            }
        }

        // Disable assignment when no tasks are selected
        assignMissionButton.interactable =
            selectedTasks.Count > 0 && !planning;
    }

    private void SubmitSimulationRoute(LunarWeightedPathfinder.Route route)
    {
        if (simulationBridge == null || simulationBridge.serverUrl != "ws://127.0.0.1:8765" ||
            !simulationBridge.TelemetryActive || simulationBridge.physicalExecutionEnabled ||
            (simulationBridge.telemetrySource != "synthetic" && simulationBridge.telemetrySource != "ros2_unverified"))
        {
            ShowSimulationStatus("Waiting for a local simulation bridge. Assign again after connecting.");
            return;
        }

        if (route.nodes.Count < 2 || route.nodes.Count > 1000)
        {
            ShowSimulationStatus("The bridge accepts routes with 2 to 1,000 waypoints.");
            return;
        }

        // The simulator starts at its local origin with its axes aligned to Unity.
        Vector3 origin = terrainPlanner.WorldPosition(route.nodes[0].position);
        var waypoints = new MissionController.MissionWaypoint[route.nodes.Count];
        for (int i = 0; i < waypoints.Length; i++)
        {
            Vector3 point = terrainPlanner.WorldPosition(route.nodes[i].position) - origin;
            waypoints[i] = new MissionController.MissionWaypoint(point.x, point.z);
        }

        simulationMissionId = "fetch_water_" + System.Guid.NewGuid().ToString("N");
        simulationGeneration = simulationBridge.connectionGeneration;
        acknowledgmentDeadline = Time.realtimeSinceStartup + 10f;
        var request = new MissionController.MissionRequest { mission_id = simulationMissionId, waypoints = waypoints };
        ShowSimulationStatus("Waiting for the bridge to acknowledge the route.");
        _ = simulationBridge.SendMessageToBridge(JsonUtility.ToJson(request));
    }

    private void Update()
    {
        if (simulationMissionId == null) return;
        if (!simulationBridge.TelemetryActive || simulationBridge.connectionGeneration != simulationGeneration ||
            simulationBridge.physicalExecutionEnabled)
        {
            simulationMissionId = null;
            ShowSimulationStatus("Bridge connection interrupted. Assign again after connecting.");
        }
        else if (acknowledgmentDeadline > 0f && Time.realtimeSinceStartup >= acknowledgmentDeadline)
        {
            simulationMissionId = null;
            ShowSimulationStatus("No acknowledgment received. Check the bridge before retrying.");
        }
    }

    private void OnSimulationAcknowledgment(string json)
    {
        if (simulationMissionId == null || acknowledgmentDeadline <= 0f ||
            simulationBridge.connectionGeneration != simulationGeneration) return;
        var ack = JsonUtility.FromJson<MissionController.MissionAcknowledgment>(json);
        if (ack == null || (ack.mission?.mission_id ?? ack.mission_id) != simulationMissionId) return;

        acknowledgmentDeadline = 0f;
        if (ack.physical_execution_enabled || !ack.accepted)
        {
            simulationMissionId = null;
            ShowSimulationStatus(ack.physical_execution_enabled ? "Unexpected physical execution response." : "Route rejected. " + ack.error);
            return;
        }

        if (simulationBridge.telemetrySource == "synthetic" && ack.mission?.execution_enabled == false)
        {
            simulationMissionId = null;
            ShowSimulationStatus("Route validated by the synthetic bridge.");
            return;
        }

        ShowSimulationStatus("Route accepted. Waiting for simulator progress.");
    }

    private void OnSimulationTelemetry(string _)
    {
        if (simulationMissionId == null || simulationBridge.connectionGeneration != simulationGeneration ||
            simulationBridge.physicalExecutionEnabled || simulationBridge.missionId != simulationMissionId) return;

        string status = simulationBridge.missionStatus;
        if (string.IsNullOrEmpty(status)) return;
        acknowledgmentDeadline = 0f;
        ShowSimulationStatus(status);
        switch (status.ToLowerInvariant())
        {
            case "completed":
            case "failed":
            case "fault":
            case "cancelled":
                simulationMissionId = null;
                break;
        }
    }

    private void ShowSimulationStatus(string status)
    {
        if (progressText != null) progressText.text = routeSummary + "\nSimulation bridge: " + status;
    }

    public async void AssignMission()
    {
        if (planning || !ControlsAvailable) return;
        UpdateAssignedTasks();
        if (selectedTasks.Count == 0) return;
        var activeDemo = FindFirstObjectByType<LunarGraphAStarDemo>();
        if (activeDemo != null)
        {
            if (!activeDemo.CanAssignMission)
            {
                if (assignedTasksText != null) assignedTasksText.text = "Base Camp is still loading. Try Assign Mission again once the rover is ready.";
                return;
            }
            activeDemo.ClearPlaybackRoute();
        }
        planning = true;
        int revision = taskRevision;
        assignMissionButton.interactable = false;
        var destinations = new List<Transform>();
        var labels = new List<string> { "Rover (current position)" };
        if (findWaterToggle.isOn) { destinations.Add(terrainPlanner.waterDock); labels.Add("Water Tank dock"); }
        if (collectWaterToggle.isOn) { destinations.Add(terrainPlanner.waterDock); labels.Add("Water collection — dock"); }
        if (depositWaterToggle.isOn) { destinations.Add(terrainPlanner.waterDock); labels.Add("Water tank dock"); }
        if (returnToBaseToggle.isOn)
        {
            var departure = activeDemo?.DeparturePoint;
            destinations.Add(departure != null ? departure : terrainPlanner.baseCamp);
            labels.Add("Base Camp");
        }
        if (pageSwitcher != null) pageSwitcher.ShowProgress();
        if (routeOverviewText != null) routeOverviewText.text = string.Join("\n    ↓\n", labels);
        if (progressText != null) progressText.text = "Sampling Moon terrain and calculating route…";
        try
        {
            var route = await terrainPlanner.PlanAsync(destinations);
            if (this == null || revision != taskRevision) return;
            var demo = FindFirstObjectByType<LunarGraphAStarDemo>();
            bool autoStart = demo != null && demo.baseCampToWaterTank;
            if (demo != null)
            {
                demo.UseMissionRoute(route);
                if (autoStart)
                {
                    demo.ResumePlayback();
                    if (pageSwitcher != null && !submitRouteToSimulation) pageSwitcher.ShowMonitoring();
                    Debug.Log("ASSIGNED_MISSION_STARTED: " + string.Join(" → ", labels), this);
                }
            }
            routeSummary = (autoStart ? "Mission started\n" : "Terrain route ready — not started\n") +
                    $"{route.distanceMeters:F0} m · weighted cost {route.cost:F1}\n" +
                    $"Energy {route.energyWh:F2} Wh · {route.nodes.Count} waypoints · grid {terrainPlanner.GridSpacingMeters:F1} m\n" +
                    $"Stops snap to terrain grid (up to {terrainPlanner.MaximumSnapMeters:F1} m).\nSlope limit 15° · obstacle colliders checked";
            if (progressText != null) progressText.text = routeSummary;
            if (submitRouteToSimulation) SubmitSimulationRoute(route);
        }
        catch (System.OperationCanceledException)
        {
            if (activeDemo != null) activeDemo.ClearPlaybackRoute();
            if (this != null && revision == taskRevision && progressText != null) progressText.text = "Planning cancelled";
        }
        catch (System.Exception error)
        {
            if (this != null && revision == taskRevision)
            {
                terrainPlanner.ClearRoute();
                if (activeDemo != null) activeDemo.ClearPlaybackRoute();
                if (progressText != null) progressText.text = "Route unavailable: " + error.Message;
                Debug.LogWarning("Mission route: " + error.Message, this);
            }
        }
        finally
        {
            if (this != null)
            {
                planning = false;
                if (assignMissionButton != null) assignMissionButton.interactable = selectedTasks.Count > 0;
            }
        }
    }
}
