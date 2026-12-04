using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Feeds demo telemetry into the team's existing Git HUD cards; creates no replacement UI.
[DefaultExecutionOrder(10000)]
public class LunarTeamHudBridge : MonoBehaviour
{
    const float TelemetryIntervalSeconds = 0.1f;
    LunarGraphAStarDemo demo;
    TMP_Text[] labels;
    Button[] controls;
    CombinedDemoRoverStatusUI status;
    float nextTelemetryUpdate;

    void Start()
    {
        demo = GetComponent<LunarGraphAStarDemo>();
        var hud = GameObject.Find("MissionControlData");
        if (hud == null) { Debug.LogWarning("The team's MissionControlData HUD is missing."); return; }
        var canvas = hud.GetComponent<Canvas>();
        canvas.targetDisplay = 0;
        canvas.enabled = true;
        labels = hud.GetComponentsInChildren<TMP_Text>(true);
        var buttons = hud.GetComponentsInChildren<Button>(true);
        controls = buttons.Where(button => button.name == "StartButton" ||
            button.name == "PauseButton" || button.name == "ResetButton").ToArray();
        status = hud.GetComponent<CombinedDemoRoverStatusUI>();
        var switcher = hud.GetComponent<CombinedDemoSwitchHUDPage>();
        if (switcher != null) switcher.ShowMonitoring();
        Debug.Log($"TEAM_HUD_CONNECTED: {labels.Length} existing text fields, {buttons.Length} original buttons.");
    }

    void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (demo == null || labels == null || now < nextTelemetryUpdate) return;
        nextTelemetryUpdate = now + TelemetryIntervalSeconds;
        bool ready = demo.Ready;
        string currentStatus = demo.Status;
        float percent = demo.RouteDistance > 0 ? (float)(100 * demo.TraveledMeters / demo.RouteDistance) : 0;
        foreach (var label in labels)
        {
            switch (label.name)
            {
                case "RoverStatus": label.text = currentStatus; break;
                case "SpeedValue": label.text = $"{demo.ActualSpeed:F1} m/s"; break;
                case "BatteryValue": label.text = $"{demo.BatteryCapacityWh - demo.ConsumedEnergyWh:F1} Wh"; break;
                case "BatteryEstimateValue": label.text = $"{demo.EstimatedEnergyWh:F2} Wh"; break;
                case "FeasibilityValue": label.text = ready ? "Route feasible · 15° limit" : currentStatus; break;
                case "RouteValue": label.text = ready ? $"{demo.RouteDistance:F1} m · {demo.WaypointCount} points\nCost {demo.WeightedCost:F1}" : "Waiting for a route"; break;
                case "ProgressValue": label.text = ready ? $"{percent:F0}% · {demo.TraveledMeters:F0}/{demo.RouteDistance:F0} m" : "Preparing"; break;
                case "SlopeValue": label.text = $"{demo.CurrentSlopeDegrees:F1}° / 15° limit"; break;
                case "ObstacleValue": label.text = ready ? $"{demo.BlockedObstacleEdges:N0} edges blocked" : "Checking route"; break;
                case "WarningValue": label.text = ready ? $"Simulation · replans: {demo.ReplanCount}\nV/O: view · +/−: zoom" : currentStatus; break;
            }
        }
        if (status != null) status.SetProgress(ready ? $"{percent:F0}% · {currentStatus}" : currentStatus);
        foreach (var button in controls)
            if (button.interactable != ready) button.interactable = ready;
    }
}
