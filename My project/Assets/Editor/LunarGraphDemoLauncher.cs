using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LunarGraphDemoLauncher
{
    const string DemoPath = "Assets/Scenes/LunarSouthPole_CombinedAStarDemo.unity";
    [InitializeOnLoadMethod]
    static void Initialize()
    {
        EditorApplication.update -= CheckRequest;
        EditorApplication.update += CheckRequest;
    }
    static void CheckRequest()
    {
        if (!File.Exists("Library/LunarGraphDemo.request") || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying)
        {
            EditorApplication.isPlaying = false;
            return;
        }
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete("Library/LunarGraphDemo.request");
        EditorApplication.delayCall += Launch;
    }

    [MenuItem("Tools/Lunar Route/Start A Star Demo")]
    public static void Launch()
    {
        if (EditorApplication.isPlaying) return;
        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(DemoPath))
            AssetDatabase.CopyAsset("Assets/Scenes/LunarSouthPole_Cesium.unity", DemoPath);
        EditorSceneManager.OpenScene(DemoPath);
        LunarRouteValidation.Run();
        if (Object.FindFirstObjectByType<LunarGraphAStarDemo>() == null)
            new GameObject("Combined A Star Rover Demo").AddComponent<LunarGraphAStarDemo>();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        var demo = Object.FindFirstObjectByType<LunarGraphAStarDemo>();
        if (demo.GetComponent<LunarTeamHudBridge>() == null) demo.gameObject.AddComponent<LunarTeamHudBridge>();
        demo.startInOverview = false;
        demo.overviewSize = 85;
        EditorUtility.SetDirty(demo);
        var hud = GameObject.Find("MissionControlData")?.GetComponent<Canvas>();
        if (hud != null) { hud.targetDisplay = 0; EditorUtility.SetDirty(hud); }
        EditorSceneManager.SaveOpenScenes();
        EditorApplication.isPlaying = true;
    }
}
