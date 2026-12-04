using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class LunarTeamHudValidation
{
    [InitializeOnLoadMethod]
    static void Initialize() { EditorApplication.update -= CheckRequest; EditorApplication.update += CheckRequest; }
    static void CheckRequest()
    {
        const string request = "Library/LunarTeamHudValidation.request";
        if (!File.Exists(request) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        var demo = UnityEngine.Object.FindFirstObjectByType<LunarGraphAStarDemo>();
        if (demo == null || (!demo.Ready && !demo.CanAssignMission)) return;
        File.Delete(request); Validate(demo);
    }
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    static async void Validate(LunarGraphAStarDemo demo)
    {
        try
        {
            var hud = GameObject.Find("MissionControlData");
            Check(hud != null && hud.GetComponent<Canvas>().enabled, "Original Git desktop HUD must be visible.");
            Check(hud.GetComponent<Canvas>().targetDisplay == 0, "HUD must render on Display 1 with the rover camera.");
            Check(typeof(LunarGraphAStarDemo).GetMethod("OnGUI", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic) == null,
                "Replacement OnGUI panel must be removed.");
            var tiles = demo.Planner.GetComponent<CombinedDemoTerrainSampler>().moonTiles;
            Check(tiles != null && tiles.forbidHoles, "The Moon tileset must retain parent tiles while loading detail.");
            var cameras = tiles.GetComponentInParent<CesiumForUnity.CesiumCameraManager>();
            Check(cameras != null && !cameras.useMainCamera && !cameras.useSceneViewCameraInEditor,
                "Cesium must load from the active demonstration camera.");
            demo.SwitchView(true);
            Check(cameras.additionalCameras.Count(camera => camera != null && camera.enabled) == 1 &&
                cameras.additionalCameras.Any(camera => camera != null && camera.enabled && camera.orthographic),
                "Cesium must switch to the overview camera.");
            demo.SwitchView(false);
            Check(cameras.additionalCameras.Count(camera => camera != null && camera.enabled) == 1 &&
                cameras.additionalCameras.Any(camera => camera != null && camera.enabled && !camera.orthographic),
                "Cesium must switch to the rover camera.");
            Debug.Log("ROVER_TERRAIN_CAMERA_PASS: parent tiles retained and Cesium switched between both views.");
            if (!demo.Ready)
            {
                var mission = hud.GetComponentInChildren<CombinedDemoMissionPlanningUI>(true);
                Check(mission != null && mission.pageSwitcher != null, "Mission Planning must be available.");
                mission.pageSwitcher.ShowPlanning();
                await Task.Yield();
                mission.findWaterToggle.isOn = true;
                mission.collectWaterToggle.isOn = false;
                mission.depositWaterToggle.isOn = false;
                mission.returnToBaseToggle.isOn = true;
                Check(mission.assignMissionButton.isActiveAndEnabled && mission.assignMissionButton.interactable,
                    "Assign Mission must be available after selecting Water Tank and Return to Base.");
                mission.assignMissionButton.onClick.Invoke();
                var planningDeadline = DateTime.UtcNow.AddMinutes(3);
                while (demo != null && !demo.Ready && !mission.assignMissionButton.interactable &&
                    DateTime.UtcNow < planningDeadline) await Task.Delay(250);
                Check(demo != null && demo.Ready, $"Water Tank and Base Camp route was not assigned. {mission.progressText?.text}");
                var route = demo.ActiveRoute;
                Check(route.nodes.Count > 2 && route.energyWh > 0 &&
                    Math.Abs(route.segmentEnergyWh.Sum() - route.energyWh) < 0.001, "Mission route has invalid waypoints or energy.");
                if (demo.Planner.addDemoRouteBoulder)
                {
                    var boulder = GameObject.Find(LunarMissionRoutePlanner.DemoRouteBoulderName);
                    Check(boulder != null && boulder.GetComponent<Renderer>() != null &&
                        boulder.GetComponent<Collider>() != null, "The demo boulder must be visible and collidable.");
                    for (int i = 1; i < route.nodes.Count; i++)
                    {
                        var from = demo.Planner.WorldPosition(route.nodes[i - 1].position);
                        var to = demo.Planner.WorldPosition(route.nodes[i].position);
                        Check(demo.Planner.SegmentIsClear(from, to), $"Waypoint segment {i} crosses an obstacle.");
                    }
                    Debug.Log("DEMO_BOULDER_DETOUR_PASS: both legs clear the copied boulder.");
                }
                int completed = demo.CompletedRuns;
                var playbackDeadline = DateTime.UtcNow.AddMinutes(3);
                while (demo != null && demo.CompletedRuns == completed && DateTime.UtcNow < playbackDeadline) await Task.Delay(250);
                Check(demo != null && demo.CompletedRuns > completed && demo.Planner.NextStop == null,
                    "Rover did not complete the assigned Water Tank and Base Camp stops.");
                Debug.Log($"WATER_BASE_MISSION_PASS: {route.distanceMeters:F1} m, {route.nodes.Count} waypoints, {route.energyWh:F3} Wh.");
            }
            var buttons = hud.GetComponentsInChildren<Button>(true);
            Button Button(string name) => buttons.First(button => button.name == name);
            Button("PauseButton").onClick.Invoke();
            double stopped = demo.TraveledMeters;
            await Task.Delay(300);
            Check(demo != null && !demo.IsRunning && Math.Abs(demo.TraveledMeters - stopped) < 0.001, "Original Pause button must stop playback.");
            Button("ResetButton").onClick.Invoke();
            Check(!demo.IsRunning && demo.TraveledMeters == 0 && demo.ConsumedEnergyWh == 0, "Original Reset button must reset and wait for Start.");
            Button("StartButton").onClick.Invoke();
            await Task.Delay(500);
            Check(demo.IsRunning && demo.TraveledMeters > 0, "Original Start button must move the rover.");
            var labels = hud.GetComponentsInChildren<TMP_Text>(true);
            Check(labels.Any(label => label.name == "BatteryEstimateValue" && label.text.Contains("Wh")), "Original battery estimate card must display route energy.");
            Check(labels.Any(label => label.name == "RouteValue" && label.text.Contains("points")), "Original route card must receive route waypoints.");
            File.WriteAllText("Library/LunarTeamHudValidation.result", "PASS: original Git HUD visible; replacement panel removed; original Pause/Reset/Start buttons verified; route and battery cards updated.");
            Debug.Log("TEAM_HUD_VALIDATION_PASS: original HUD and playback buttons verified.");
        }
        catch (Exception error)
        {
            File.WriteAllText("Library/LunarTeamHudValidation.result", "FAIL: " + error);
            Debug.LogException(error);
        }
    }
}
