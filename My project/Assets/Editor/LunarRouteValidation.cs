using System;
using System.IO;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Run from Tools after graph changes. An import-time request is used for local verification.
public static class LunarRouteValidation
{
    const string Request = "Library/LunarRouteValidation.request";
    [InitializeOnLoadMethod]
    static void Initialize()
    {
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Request);
            Run();
        };
    }
    static void Check(bool condition, string name)
    { if (!condition) throw new Exception(name); }

    [MenuItem("Tools/Lunar Route/Validate and Wire Current Scene")]
    public static void Run()
    {
        try
        {
            var grid = new double3[9];
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++) grid[row * 3 + col] = new double3(col * 0.001, row * 0.001, 0);
            var graph = new CombinedDemoGraphGenerator().GenerateGraph(grid, 3);
            Check(graph[0].edges.Count == 3 && graph[4].edges.Count == 8, "8-connected topology");
            var flat = LunarWeightedPathfinder.FindRoute(graph[0], graph[8]);
            Check(flat.nodes.Count == 3 && Math.Abs(flat.cost - flat.distanceMeters) < 1e-8, "Flat diagonal route");
            grid[4].z = 100;
            graph = new CombinedDemoGraphGenerator().GenerateGraph(grid, 3);
            Check(graph[4].edges.TrueForAll(edge => !edge.traversable), "Steep edges blocked");
            var around = LunarWeightedPathfinder.FindRoute(graph[0], graph[8]);
            Check(!around.nodes.Contains(graph[4]), "Slope detour");
            grid[4].z = 1;
            graph = new CombinedDemoGraphGenerator().GenerateGraph(grid, 3);
            Check(graph[4].edges.TrueForAll(edge => edge.traversable && edge.cost > edge.horizontalDistance), "Slope penalty applied");
            var a = new LunarNode(); var b = new LunarNode(); var c = new LunarNode();
            a.edges.Add(new LunarEdge { destination = c, traversable = true, cost = 10, horizontalDistance = 1 });
            a.edges.Add(new LunarEdge { destination = b, traversable = true, cost = 1, horizontalDistance = 2 });
            b.edges.Add(new LunarEdge { destination = c, traversable = true, cost = 1, horizontalDistance = 2 });
            var weighted = LunarWeightedPathfinder.FindRoute(a, c);
            Check(weighted.nodes.Count == 3 && weighted.cost == 2 && weighted.distanceMeters == 4, "Weighted cost beats shortest distance");
            Check(LunarWeightedPathfinder.FindRoute(a, a).cost == 0, "Same node");
            bool unreachable = false;
            try { LunarWeightedPathfinder.FindRoute(c, a); } catch (InvalidOperationException) { unreachable = true; }
            Check(unreachable, "Disconnected graph rejected");
            a.edges[0].cost = double.NaN;
            bool invalid = false;
            try { LunarWeightedPathfinder.FindRoute(a, c); } catch (InvalidOperationException) { invalid = true; }
            Check(invalid, "Invalid costs rejected");
            int wired = 0;
            foreach (var ui in UnityEngine.Object.FindObjectsByType<CombinedDemoMissionPlanningUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var planner = ui.GetComponent<LunarMissionRoutePlanner>();
                if (planner == null) planner = Undo.AddComponent<LunarMissionRoutePlanner>(ui.gameObject);
                planner.ResolveSceneReferences();
                Check(planner.rover != null && planner.waterDock != null && planner.baseCamp != null && planner.georeference != null,
                    "Scene route markers resolved");
                Check(planner.GetComponent<CombinedDemoTerrainSampler>().moonTiles != null, "Moon tileset resolved");
                ValidateBoulderDetour(planner);
                ui.terrainPlanner = planner;
                EditorUtility.SetDirty(ui); EditorUtility.SetDirty(planner); EditorUtility.SetDirty(planner.GetComponent<CombinedDemoTerrainSampler>());
                if (!EditorApplication.isPlaying) EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
                wired++;
            }
            Check(wired > 0, "Mission planning UI found");
            if (!EditorApplication.isPlaying) EditorSceneManager.SaveOpenScenes();
            File.WriteAllText("Library/LunarRouteValidation.result", $"PASS: graph, slope, and boulder detour checks; {wired} mission UI wired. {DateTime.UtcNow:O}");
            Debug.Log("Lunar route validation passed; scene wiring saved.");
        }
        catch (Exception error)
        {
            File.WriteAllText("Library/LunarRouteValidation.result", "FAIL: " + error);
            Debug.LogException(error);
        }
    }

    static void ValidateBoulderDetour(LunarMissionRoutePlanner planner)
    {
        const int dimension = 5;
        var origin = new Vector3(10000, 10000, 10000);
        var grid = new double3[dimension * dimension];
        for (int row = 0; row < dimension; row++)
            for (int col = 0; col < dimension; col++)
                grid[row * dimension + col] = planner.ToGeographic(origin + new Vector3(col * 16, 0, row * 16));

        var graph = new CombinedDemoGraphGenerator().GenerateGraph(grid, dimension);
        var start = graph[10];
        var goal = graph[14];
        var before = LunarWeightedPathfinder.FindRoute(start, goal);
        Check(before.nodes.Contains(graph[12]), "Unobstructed route crosses center node");

        var boulder = new GameObject("Temporary boulder detour test");
        boulder.hideFlags = HideFlags.HideAndDontSave;
        boulder.transform.position = origin + new Vector3(32, 2, 32);
        boulder.AddComponent<BoxCollider>().size = new Vector3(8, 8, 8);
        try
        {
            planner.BlockObstacles(graph);
            var detour = LunarWeightedPathfinder.FindRoute(start, goal);
            Check(!detour.nodes.Contains(graph[12]) && detour.distanceMeters > before.distanceMeters,
                "Route detours around a boulder on terrain with no steep slope");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(boulder);
            Physics.SyncTransforms();
        }
    }
}
