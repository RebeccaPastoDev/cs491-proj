#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEditor;
using System.Diagnostics;

// Records the real Game view, including the team's original HUD. No replacement overlay.
public class LunarDemoRecording : MonoBehaviour
{
    System.Diagnostics.Process encoder;
    public string encoderPath;
    StreamWriter chapters;
    LunarGraphAStarDemo demo;
    int frames;
    string directory;
    [InitializeOnLoadMethod]
    static void Initialize() { EditorApplication.update -= Poll; EditorApplication.update += Poll; }
    static void Poll()
    {
        const string request = "Library/LunarDemoRecording.request";
        if (!File.Exists(request) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        var demo = UnityEngine.Object.FindFirstObjectByType<LunarGraphAStarDemo>();
        if (demo == null || !demo.Ready || UnityEngine.Object.FindFirstObjectByType<LunarDemoRecording>() != null) return;
        string executable = File.ReadAllText(request).Trim();
        File.Delete(request);
        demo.gameObject.AddComponent<LunarDemoRecording>().encoderPath = executable;
    }
    void Chapter(string text) { chapters.WriteLine($"{frames / 15.0:F2}\t{text}"); chapters.Flush(); UnityEngine.Debug.Log("DEMO_CHAPTER: " + text); }
    IEnumerator Start()
    {
        demo = GetComponent<LunarGraphAStarDemo>();
        Time.captureFramerate = 15;
        directory = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../DemoExports"));
        Directory.CreateDirectory(directory);
        chapters = new StreamWriter(Path.Combine(directory, "chapters.tsv"));
        demo.loop = false; demo.SetPhysicsMotion(false); demo.replaySpeedMetersPerSecond = 4;
        demo.ResetPlayback(); demo.SwitchView(true);
        Chapter("Original team environment, original HUD — Display 1");
        yield return Capture(8);
        Chapter($"C# A* on Nick's sampled graph | {demo.WaypointCount} points | {demo.RouteDistance:F1} m | {demo.EstimatedEnergyWh:F2} Wh");
        demo.ResumePlayback(); yield return Capture(10);
        Chapter("Rover follow view — cyan path, live mission progress and energy estimate");
        demo.SwitchView(false); yield return Capture(18);
        Chapter("Original Pause and Start controls — simulation telemetry");
        var hud = GameObject.Find("MissionControlData");
        foreach(var button in hud.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if(button.name == "PauseButton") button.onClick.Invoke();
        yield return Capture(4);
        foreach(var button in hud.GetComponentsInChildren<UnityEngine.UI.Button>(true)) if(button.name == "StartButton") button.onClick.Invoke();
        yield return Capture(8);
        Chapter("Overview — route completion on the updated Cesium lunar terrain");
        demo.SwitchView(true); yield return Capture(12);
        demo.PausePlayback();
        Chapter("Dynamic obstacle test — new obstacle blocks the planned edge");
        demo.ResetPlayback(); demo.SwitchView(false);
        var route = demo.ActiveRoute;
        var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube); obstacle.name = "Dynamic demonstration obstacle";
        obstacle.transform.position = demo.Planner.WorldPosition(route.nodes[3].position, 2);
        obstacle.transform.localScale = new Vector3(3, 4, 3); Physics.SyncTransforms();
        demo.ResumePlayback(); yield return Capture(20);
        UnityEngine.Object.Destroy(obstacle);
        Chapter($"Replanning result: {demo.ReplanCount} successful reroutes | simulated battery model");
        demo.SwitchView(true); yield return Capture(8);
        FinishEncoder(); chapters.Dispose(); chapters = null; Time.captureFramerate = 0;
        File.WriteAllText(Path.Combine(directory, "recording-result.txt"), $"Recorded {frames} frames at 15 fps. Replans: {demo.ReplanCount}. Runs: {demo.CompletedRuns}. Status: {demo.Status}");
        UnityEngine.Debug.Log("DEMO_RECORDING_COMPLETE: " + directory);
        RunMissionChecks();
    }
    IEnumerator Capture(float seconds)
    {
        int count = Mathf.RoundToInt(seconds * 15);
        float next = Time.realtimeSinceStartup;
        for(int i=0;i<count;i++)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            int width = shot.width & ~1, height = shot.height & ~1;
            if(encoder == null)
            {
                if(string.IsNullOrEmpty(encoderPath)) encoderPath = Environment.GetEnvironmentVariable("LUNAR_FFMPEG") ?? "/opt/homebrew/bin/ffmpeg";
                encoder = new System.Diagnostics.Process { StartInfo = new System.Diagnostics.ProcessStartInfo {
                    FileName=encoderPath, Arguments=$"-y -loglevel error -f rawvideo -pix_fmt rgba -s {width}x{height} -r 15 -i - -vf vflip -c:v libx264 -preset ultrafast -crf 20 -pix_fmt yuv420p \"{Path.Combine(directory, "unity-gameplay-raw.mp4")}\"",
                    UseShellExecute=false, RedirectStandardInput=true, CreateNoWindow=true } };
                encoder.Start();
            }
            var render = RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32);
            Graphics.Blit(shot,render); var previous=RenderTexture.active; RenderTexture.active=render;
            var frame=new Texture2D(width,height,TextureFormat.RGBA32,false);
            frame.ReadPixels(new Rect(0,0,width,height),0,0); frame.Apply();
            byte[] pixels=frame.GetRawTextureData<byte>().ToArray();
            encoder.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
            RenderTexture.active=previous; RenderTexture.ReleaseTemporary(render);
            UnityEngine.Object.Destroy(frame); UnityEngine.Object.Destroy(shot); frames++; next += 1f/15;
        }
    }
    async void RunMissionChecks()
    {
        try
        {
            demo.PausePlayback(); demo.SetPhysicsMotion(false); demo.ResetPlayback();
            var planner = demo.Planner; planner.ResolveSceneReferences();
            var route = await planner.PlanAsync(new[] { planner.waterDock, planner.baseCamp });
            demo.UseMissionRoute(route); demo.replaySpeedMetersPerSecond = 30; demo.ResumePlayback();
            int completed=demo.CompletedRuns;
            var deadline=DateTime.UtcNow.AddMinutes(3);
            while(demo.CompletedRuns==completed && DateTime.UtcNow<deadline) await Task.Delay(500);
            if(demo.CompletedRuns==completed) throw new Exception("Water dock / base mission did not complete: " + demo.Status);
            File.WriteAllText(Path.Combine(directory,"mission-result.txt"), $"PASS water dock then basecamp: {route.distanceMeters:F1} m, {route.energyWh:F3} Wh, {route.nodes.Count} waypoints; maximum snap {planner.MaximumSnapMeters:F2} m. Simulation replay, not collection hardware.");
            UnityEngine.Debug.Log("WATER_BASE_MISSION_PASS");
        }
        catch(Exception e) { File.WriteAllText(Path.Combine(directory,"mission-result.txt"), "FAIL: " + e); UnityEngine.Debug.LogException(e); }
    }
    void FinishEncoder()
    {
        if(encoder == null) return;
        encoder.StandardInput.Close();
        if(!encoder.WaitForExit(10000)) encoder.Kill();
        encoder.Dispose(); encoder=null;
    }
    void OnDisable() { Time.captureFramerate = 0; FinishEncoder(); chapters?.Dispose(); chapters=null; }
}

#endif
