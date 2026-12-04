using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;

// Applies the original demo's detailed-height placement correction to the latest team environment, at runtime.
public static class LunarCombinedEnvironment
{
    public static async Task<int> AlignAsync(LunarMissionRoutePlanner planner)
    {
        var group = GameObject.Find("BaseCampObjects")?.transform;
        if (group == null) return 0;
        var parts = new List<Transform>(); var boxes = new List<Bounds>();
        void Add(Transform part)
        {
            bool found = false; Bounds box = default;
            foreach (var renderer in part.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is LineRenderer) continue;
                if (!found) { box = renderer.bounds; found = true; } else box.Encapsulate(renderer.bounds);
            }
            if (found) { parts.Add(part); boxes.Add(box); }
        }
        foreach (Transform child in group)
        {
            if (!child.gameObject.activeInHierarchy) continue;
            if (child.name == "Rocks") { foreach (Transform part in child) Add(part); }
            else Add(child);
        }
        var locations = new double3[parts.Count];
        for (int i = 0; i < parts.Count; i++) locations[i] = planner.ToGeographic(boxes[i].center);
        using (var cancellation = new CancellationTokenSource(System.TimeSpan.FromSeconds(90)))
        {
            var sampled = await planner.GetComponent<CombinedDemoTerrainSampler>().SampleAsync(locations, cancellation.Token);
            int aligned = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                if (!math.all(math.isfinite(sampled[i]))) continue;
                float shift = planner.WorldPosition(sampled[i]).y - boxes[i].min.y;
                if (parts[i].name.StartsWith("Rocks_")) shift -= boxes[i].size.y * 0.04f;
                parts[i].position += Vector3.up * shift;
                aligned++;
            }
            Physics.SyncTransforms();
            Debug.Log($"COMBINED_ENVIRONMENT_READY: {aligned}/{parts.Count} original groups aligned to detailed Moon terrain.");
            return aligned;
        }
    }
}
