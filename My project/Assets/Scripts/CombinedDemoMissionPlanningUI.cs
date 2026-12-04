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
    private bool planning;
    private int taskRevision;

    private readonly List<string> selectedTasks = new List<string>();

    void OnEnable()
    {
        if (terrainPlanner == null)
            terrainPlanner = GetComponent<LunarMissionRoutePlanner>() ?? gameObject.AddComponent<LunarMissionRoutePlanner>();
        terrainPlanner.ResolveSceneReferences();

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
                    if (pageSwitcher != null) pageSwitcher.ShowMonitoring();
                    Debug.Log("ASSIGNED_MISSION_STARTED: " + string.Join(" → ", labels), this);
                }
            }
            if (progressText != null)
                progressText.text = (autoStart ? "Mission started\n" : "Terrain route ready — not started\n") +
                    $"{route.distanceMeters:F0} m · weighted cost {route.cost:F1}\n" +
                    $"Energy {route.energyWh:F2} Wh · {route.nodes.Count} waypoints · grid {terrainPlanner.GridSpacingMeters:F1} m\n" +
                    $"Stops snap to terrain grid (up to {terrainPlanner.MaximumSnapMeters:F1} m).\nSlope limit 15° · obstacle colliders checked";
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
