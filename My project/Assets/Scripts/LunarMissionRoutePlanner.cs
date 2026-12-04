using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CesiumForUnity;
using Stopwatch = System.Diagnostics.Stopwatch;
using Unity.Mathematics;
using UnityEngine;

[RequireComponent(typeof(CombinedDemoTerrainSampler))]
public class LunarMissionRoutePlanner : MonoBehaviour
{
    public CesiumGeoreference georeference;
    public Transform rover;
    public Transform waterDock;
    public Transform baseCamp;
    [Range(11, 201)] public int gridDimension = 101;
    [Min(1)] public float minimumSpacingMeters = 5;
    [Min(1)] public float batteryCapacityWh = 250;
    public bool addDemoRouteBoulder;
    public const string DemoRouteBoulderName = "Route demo boulder";
    GameObject demoRouteBoulder;
    double3[] cachedGrid;
    bool[] cachedSamples;
    int cachedDimension;
    readonly List<LunarNode> remainingStops = new List<LunarNode>();
    readonly List<LunarNode> plannedStops = new List<LunarNode>();
    readonly Dictionary<LunarNode, string> stopNames = new Dictionary<LunarNode, string>();
    public string NextStop => remainingStops.Count > 0 && stopNames.TryGetValue(remainingStops[0], out var name)
        ? name : null;
    public LunarWeightedPathfinder.Route CurrentRoute { get; private set; }
    public double GridSpacingMeters { get; private set; }
    public double MaximumSnapMeters { get; private set; }
    LineRenderer routeLine;
    Material routeMaterial;
    CancellationTokenSource pending;
    readonly Collider[] overlapHits = new Collider[32];
    readonly RaycastHit[] sweepHits = new RaycastHit[32];
    Vector3[] routePositions;
    Matrix4x4 routeWorldMatrix;
    double4x4 routeEcefMatrix;

    public void ResolveSceneReferences()
    {
        if (georeference == null) georeference = FindFirstObjectByType<CesiumGeoreference>();
        if (rover == null)
        {
            var status = FindFirstObjectByType<CombinedDemoRoverStatusUI>();
            if (status != null) rover = status.rover;
            if (rover == null)
            {
                var controller = FindFirstObjectByType<MecanumRoverController>();
                if (controller != null) rover = controller.transform;
            }
        }
        if (waterDock == null) waterDock = GameObject.Find("WaterDock_Target")?.transform;
        if (baseCamp == null || baseCamp.name == "BaseCampMarker")
            baseCamp = GameObject.Find("Basecamp")?.transform ?? GameObject.Find("BaseCampMarker")?.transform;
        var sampler = GetComponent<CombinedDemoTerrainSampler>();
        if (sampler.moonTiles == null && georeference != null)
        {
            foreach (var tiles in georeference.GetComponentsInChildren<Cesium3DTileset>())
                if (tiles.name == "Cesium Moon") { sampler.moonTiles = tiles; break; }
        }
    }

    public void ClearRoute()
    {
        pending?.Cancel();
        CurrentRoute = null;
        remainingStops.Clear();
        plannedStops.Clear();
        stopNames.Clear();
        if (routeLine != null) routeLine.positionCount = 0;
    }

    public async Task<LunarWeightedPathfinder.Route> PlanAsync(IReadOnlyList<Transform> destinations)
    {
        ClearRoute();
        pending?.Dispose();
        pending = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancellation = pending.Token;
        ResolveSceneReferences();
        if (georeference == null || rover == null)
            throw new InvalidOperationException("Assign the Moon georeference and active rover.");
        if (destinations.Count == 0) throw new InvalidOperationException("Choose a mission destination.");
        var locations = new List<double3> { ToGeographic(rover.position) };
        foreach (var destination in destinations)
        {
            if (destination == null) throw new InvalidOperationException("A mission destination marker is missing.");
            locations.Add(ToGeographic(destination.position));
        }
        double3 minimum = locations[0], maximum = locations[0];
        foreach (var location in locations) { minimum = math.min(minimum, location); maximum = math.max(maximum, location); }
        // This local sampler intentionally rejects areas crossing the date line or spanning a lunar region.
        if (maximum.x - minimum.x > 5 || maximum.y - minimum.y > 1)
            throw new InvalidOperationException("Mission destinations exceed the local terrain planner area.");
        var center = (minimum + maximum) / 2;
        double radius = 1737400.0 + center.z;
        double northSouth = (maximum.y - minimum.y) * Math.PI / 180 * radius;
        double eastWest = (maximum.x - minimum.x) * Math.PI / 180 * radius * Math.Cos(center.y * Math.PI / 180);
        int maximumDimension = Mathf.Clamp(gridDimension | 1, 11, 201);
        double extent = Math.Max(northSouth, eastWest);
        double spacing = Math.Max(minimumSpacingMeters, extent / (maximumDimension - 7));
        if (spacing > 50) throw new InvalidOperationException("Route area requires a grid coarser than 50 m. Select closer destinations.");
        // Keep a detour margin around nearby stops without sampling an entire large grid.
        int dimension = Mathf.Min(maximumDimension, Mathf.Max(31, ((int)Math.Ceiling(extent / spacing) + 21) | 1));
        GridSpacingMeters = spacing;
        var stopwatch = Stopwatch.StartNew();
        var grid = await GetComponent<CombinedDemoTerrainSampler>().SampleGridAsync(center, dimension, spacing, cancellation);
        double samplingMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
        cancellation.ThrowIfCancellationRequested();
        if (!isActiveAndEnabled) throw new OperationCanceledException();
        cachedGrid = grid;
        cachedSamples = (bool[])GetComponent<CombinedDemoTerrainSampler>().SampledVertices.Clone();
        cachedDimension = dimension;
        var samples = cachedSamples;
        var graph = await Task.Run(() => new CombinedDemoGraphGenerator().GenerateGraph(grid, dimension, samples), cancellation);
        cancellation.ThrowIfCancellationRequested();
        BlockObstacles(graph);
        double graphMilliseconds = stopwatch.Elapsed.TotalMilliseconds - samplingMilliseconds;
        var stops = new List<LunarNode>();
        MaximumSnapMeters = 0;
        double longitudeScale = Math.Cos(center.y * Math.PI / 180);
        foreach (var location in locations)
        {
            LunarNode closest = null;
            double bestSquared = double.PositiveInfinity;
            foreach (var node in graph)
            {
                if (!node.sampled || !node.edges.Exists(edge => edge.traversable)) continue;
                double dx = (node.position.x - location.x) * longitudeScale;
                double dy = node.position.y - location.y;
                double squared = dx * dx + dy * dy;
                if (squared < bestSquared) { closest = node; bestSquared = squared; }
            }
            double best = Math.Sqrt(bestSquared) * Math.PI / 180 * radius;
            MaximumSnapMeters = Math.Max(MaximumSnapMeters, best);
            if (best > spacing) throw new InvalidOperationException("A destination lies outside the sampled terrain grid.");
            stops.Add(closest);
        }
        double minimumStep = await Task.Run(() => LunarWeightedPathfinder.MinimumEnergyStep(graph, cancellation), cancellation);
        if (addDemoRouteBoulder && demoRouteBoulder == null && destinations[0] == waterDock)
        {
            double battery = batteryCapacityWh;
            var baseline = await Task.Run(() => LunarWeightedPathfinder.FindEnergyRoute(
                stops[0], stops[1], minimumStep, battery, cancellation), cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (baseline.nodes.Count >= 7)
            {
                PlaceDemoRouteBoulder(baseline);
                BlockObstacles(graph);
            }
        }
        var combined = new List<LunarNode>();
        double totalCost = 0, totalDistance = 0, totalEnergy = 0, weightedEnergy = 0;
        var segmentEnergy = new List<double>();
        for (int i = 1; i < stops.Count; i++)
        {
            var start = stops[i - 1];
            var goal = stops[i];
            double battery = batteryCapacityWh - totalEnergy;
            var leg = await Task.Run(() => LunarWeightedPathfinder.FindEnergyRoute(start, goal, minimumStep, battery, cancellation), cancellation);
            if (combined.Count > 0) combined.RemoveAt(combined.Count - 1);
            combined.AddRange(leg.nodes);
            totalCost += leg.cost;
            totalDistance += leg.distanceMeters;
            totalEnergy += leg.energyWh; weightedEnergy += leg.weightedEnergyWh; segmentEnergy.AddRange(leg.segmentEnergyWh);
            Debug.Log($"Mission leg {i}: {destinations[i - 1].name}; {leg.distanceMeters:F1} m; {leg.nodes.Count} nodes.", this);
        }
        cancellation.ThrowIfCancellationRequested();
        CurrentRoute = new LunarWeightedPathfinder.Route(combined, totalCost, totalDistance, totalEnergy, weightedEnergy, segmentEnergy.ToArray());
        for (int i = 1; i < stops.Count; i++)
        {
            plannedStops.Add(stops[i]);
            stopNames[stops[i]] = destinations[i - 1] == waterDock ? "Water Tank dock" : destinations[i - 1].name;
        }
        ResetMissionStops();
        DrawRoute();
        Debug.Log($"Nick graph route: {combined.Count} nodes, {totalDistance:F1} m, weighted cost {totalCost:F1}, grid {spacing:F1} m.", this);
        Debug.Log($"LUNAR_PLAN_TIMING: {dimension}×{dimension} grid; sample {samplingMilliseconds:F0} ms; graph and collisions {graphMilliseconds:F0} ms; total {stopwatch.Elapsed.TotalMilliseconds:F0} ms.", this);
        return CurrentRoute;
    }

    void PlaceDemoRouteBoulder(LunarWeightedPathfinder.Route baseline)
    {
        var source = GameObject.Find("boulder_01_4k");
        if (source == null || !source.TryGetComponent<Renderer>(out _))
            throw new InvalidOperationException("The scene boulder model is unavailable.");

        int middle = baseline.nodes.Count / 2;
        var ground = WorldPosition(baseline.nodes[middle].position);
        var previous = WorldPosition(baseline.nodes[middle - 1].position);
        demoRouteBoulder = Instantiate(source, georeference.transform, true);
        demoRouteBoulder.name = DemoRouteBoulderName;
        var rock = demoRouteBoulder.transform;
        var renderer = demoRouteBoulder.GetComponent<Renderer>();
        var bounds = renderer.bounds;
        rock.localScale *= 10 / Mathf.Max(bounds.size.x, bounds.size.z);
        bounds = renderer.bounds;
        rock.position += ground - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        if (demoRouteBoulder.GetComponent<Collider>() == null)
        {
            var meshBounds = demoRouteBoulder.GetComponent<MeshFilter>().sharedMesh.bounds;
            var box = demoRouteBoulder.AddComponent<BoxCollider>();
            box.center = meshBounds.center;
            box.size = meshBounds.size;
        }
        Physics.SyncTransforms();
        if (SegmentIsClear(previous, ground))
        {
            Destroy(demoRouteBoulder);
            demoRouteBoulder = null;
            throw new InvalidOperationException("The copied boulder did not block the original route.");
        }
        Debug.Log($"DEMO_BOULDER_BLOCKED_ORIGINAL_ROUTE: waypoint {middle + 1}/{baseline.nodes.Count}.", this);
    }

    // A local demonstration chooses a reachable sampled destination, rather than inventing a flat surface.
    public async Task<LunarWeightedPathfinder.Route> PlanLocalDemoAsync()
    {
        ClearRoute();
        pending?.Dispose();
        pending = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancellation = pending.Token;
        ResolveSceneReferences();
        if (rover == null || georeference == null) throw new InvalidOperationException("Demo rover or georeference missing.");
        const int dimension = 51;
        GridSpacingMeters = 5;
        MaximumSnapMeters = 0;
        var grid = await GetComponent<CombinedDemoTerrainSampler>().SampleGridAsync(ToGeographic(rover.position), dimension, 5, cancellation);
        cancellation.ThrowIfCancellationRequested();
        cachedGrid = grid;
        cachedSamples = (bool[])GetComponent<CombinedDemoTerrainSampler>().SampledVertices.Clone();
        cachedDimension = dimension;
        var samples = cachedSamples;
        var graph = await Task.Run(() => new CombinedDemoGraphGenerator().GenerateGraph(grid, dimension, samples), cancellation);
        cancellation.ThrowIfCancellationRequested();
        BlockObstacles(graph);
        var start = graph[grid.Length / 2];
        if (!start.sampled) throw new InvalidOperationException("Rover terrain cell is unavailable; no demonstration route can start here.");
        var goal = start;
        var visited = new HashSet<LunarNode> { start };
        var queue = new Queue<LunarNode>(); queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var node = queue.Dequeue();
            if (math.lengthsq(node.position.xy - start.position.xy) > math.lengthsq(goal.position.xy - start.position.xy)) goal = node;
            foreach (var edge in node.edges)
                if (edge.traversable && visited.Add(edge.destination)) queue.Enqueue(edge.destination);
        }
        if (goal == start) throw new InvalidOperationException("No traversable terrain connects to the rover's sampled position.");
        double battery = batteryCapacityWh;
        var route = await Task.Run(() => LunarWeightedPathfinder.FindEnergyRoute(start, goal,
            LunarWeightedPathfinder.MinimumEnergyStep(graph, cancellation), battery, cancellation), cancellation);
        cancellation.ThrowIfCancellationRequested();
        CurrentRoute = route;
        plannedStops.Add(goal);
        ResetMissionStops();
        DrawRoute();
        return CurrentRoute;
    }

    public Vector3 WorldPosition(double3 geographic, double heightOffset = 0)
    {
        geographic.z += heightOffset;
        double3 local = georeference.TransformEarthCenteredEarthFixedPositionToUnity(
            georeference.ellipsoid.LongitudeLatitudeHeightToCenteredFixed(geographic));
        return georeference.transform.TransformPoint(new Vector3((float)local.x, (float)local.y, (float)local.z));
    }

    public int BlockedObstacleEdges { get; private set; }
    public void BlockObstacles(LunarNode[] graph)
    {
        if (Application.isPlaying) AddMissingBoulderColliders();
        Physics.SyncTransforms();
        BlockedObstacleEdges = 0;
        GetFootprint(out float radius, out float height);

        var positions = new Dictionary<LunarNode, Vector3>(graph.Length);
        foreach (var node in graph)
            if (node.sampled) positions.Add(node, WorldPosition(node.position));

        foreach (var node in graph)
        {
            if (!positions.TryGetValue(node, out var ground)) continue;
            Vector3 lower = ground + Vector3.up * (radius + 0.2f);
            Vector3 upper = ground + Vector3.up * Mathf.Max(radius + 0.2f, height - radius);
            bool occupied = OverlapsObstacle(lower, upper, radius);
            foreach (var edge in node.edges)
            {
                if (!edge.traversable) continue;
                bool blocked = occupied || positions.TryGetValue(edge.destination, out var target) &&
                    SweepsObstacle(lower, upper, radius, target - ground);
                if (blocked) { edge.traversable = false; BlockedObstacleEdges++; }
            }
        }
    }

    void AddMissingBoulderColliders()
    {
        foreach (var mesh in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mesh.sharedMesh == null || !mesh.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled)
                continue;
            var boulder = FindBoulderRoot(mesh.transform);
            if (boulder == null || boulder == rover || boulder.IsChildOf(rover)) continue;

            bool hasCollider = false;
            for (var part = mesh.transform; part != null; part = part.parent)
            {
                foreach (var collider in part.GetComponents<Collider>())
                    if (collider.enabled && !collider.isTrigger) { hasCollider = true; break; }
                if (hasCollider || part == boulder) break;
            }
            if (hasCollider) continue;

            var bounds = mesh.sharedMesh.bounds;
            var obstacle = mesh.gameObject.AddComponent<BoxCollider>();
            obstacle.center = bounds.center;
            obstacle.size = bounds.size;
        }
    }

    static Transform FindBoulderRoot(Transform part)
    {
        for (; part != null; part = part.parent)
        {
            if (part.name.IndexOf("boulder", StringComparison.OrdinalIgnoreCase) >= 0 ||
                part.name.IndexOf("moon_rock", StringComparison.OrdinalIgnoreCase) >= 0)
                return part;
        }
        return null;
    }

    bool IsObstacleCollider(Collider collider) => collider != null &&
        collider.transform != rover && !collider.transform.IsChildOf(rover) &&
        !(collider is TerrainCollider) &&
        (collider.GetComponentInParent<Cesium3DTileset>() == null || FindBoulderRoot(collider.transform) != null) &&
        collider.name != "BaseCampMarker";

    void GetFootprint(out float radius, out float height)
    {
        radius = 1.2f;
        height = 3;
        var footprint = rover.GetComponent<Collider>();
        if (footprint == null) return;
        var bounds = footprint.bounds;
        radius = Mathf.Max(radius, Mathf.Max(bounds.extents.x, bounds.extents.z));
        height = Mathf.Max(height, bounds.size.y);
    }

    bool OverlapsObstacle(Vector3 lower, Vector3 upper, float radius)
    {
        int count = Physics.OverlapCapsuleNonAlloc(lower, upper, radius, overlapHits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (IsObstacleCollider(overlapHits[i])) return true;
        if (count == overlapHits.Length)
            foreach (var hit in Physics.OverlapCapsule(lower, upper, radius, ~0, QueryTriggerInteraction.Ignore))
                if (IsObstacleCollider(hit)) return true;
        return false;
    }

    bool SweepsObstacle(Vector3 lower, Vector3 upper, float radius, Vector3 delta)
    {
        float distance = delta.magnitude;
        if (distance <= 0.01f) return false;
        var direction = delta / distance;
        int count = Physics.CapsuleCastNonAlloc(lower, upper, radius, direction, sweepHits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (IsObstacleCollider(sweepHits[i].collider)) return true;
        if (count == sweepHits.Length)
            foreach (var hit in Physics.CapsuleCastAll(lower, upper, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore))
                if (IsObstacleCollider(hit.collider)) return true;
        return false;
    }

    public bool SegmentIsClear(Vector3 ground, Vector3 nextGround)
    {
        GetFootprint(out float radius, out float height);
        var lower = ground + Vector3.up * (radius + 0.2f);
        var upper = ground + Vector3.up * Mathf.Max(radius + 0.2f, height - radius);
        return !OverlapsObstacle(lower, upper, radius) && !SweepsObstacle(lower, upper, radius, nextGround - ground);
    }

    public void ResetMissionStops()
    {
        remainingStops.Clear();
        remainingStops.AddRange(plannedStops);
    }

    public void MarkReached(LunarNode node)
    {
        while (remainingStops.Count > 0 && remainingStops[0].row == node.row && remainingStops[0].col == node.col)
        {
            var stop = remainingStops[0];
            if (stopNames.TryGetValue(stop, out var name)) Debug.Log($"Mission reached: {name}.", this);
            remainingStops.RemoveAt(0);
        }
    }

    public async Task<LunarWeightedPathfinder.Route> ReplanCachedAsync(LunarNode destination, double remainingBattery)
    {
        if (cachedGrid == null) throw new InvalidOperationException("No sampled terrain is available for replanning.");
        pending?.Cancel();
        pending?.Dispose();
        pending = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancellation = pending.Token;
        var grid = cachedGrid;
        var samples = cachedSamples;
        int dimension = cachedDimension;
        var graph = await Task.Run(() => new CombinedDemoGraphGenerator().GenerateGraph(grid, dimension, samples), cancellation);
        cancellation.ThrowIfCancellationRequested();
        BlockObstacles(graph);
        var location = ToGeographic(rover.position);
        LunarNode start = null;
        double best = double.PositiveInfinity;
        double longitudeScale = Math.Cos(location.y * Math.PI / 180);
        double maximumSnapSquared = Math.Pow(GridSpacingMeters * 1.5 * 180 / (Math.PI * 1737400), 2);
        foreach (var node in graph)
        {
            if (!node.sampled || !node.edges.Exists(edge => edge.traversable)) continue;
            double dx = (node.position.x - location.x) * longitudeScale, dy = node.position.y - location.y;
            double distance = dx * dx + dy * dy;
            if (distance >= best || distance > maximumSnapSquared) continue;
            var target = WorldPosition(node.position);
            var ground = rover.position;
            ground.y = target.y;
            if (SegmentIsClear(ground, target)) { start = node; best = distance; }
        }
        if (start == null)
            throw new InvalidOperationException("No clear sampled start cell near the stopped rover.");
        var goals = remainingStops.Count > 0 ? new List<LunarNode>(remainingStops) : new List<LunarNode> { destination };
        var nodes = new List<LunarNode>(); var energies = new List<double>();
        double cost = 0, distanceMeters = 0, energy = 0, weighted = 0;
        double minimumStep = await Task.Run(() => LunarWeightedPathfinder.MinimumEnergyStep(graph, cancellation), cancellation);
        foreach (var stop in goals)
        {
            var goal = graph[stop.row * dimension + stop.col];
            var leg = await Task.Run(() => LunarWeightedPathfinder.FindEnergyRoute(start, goal, minimumStep, remainingBattery - energy, cancellation), cancellation);
            if (nodes.Count > 0) nodes.RemoveAt(nodes.Count - 1);
            nodes.AddRange(leg.nodes); energies.AddRange(leg.segmentEnergyWh);
            cost += leg.cost; distanceMeters += leg.distanceMeters; energy += leg.energyWh; weighted += leg.weightedEnergyWh;
            start = goal;
        }
        var replacement = new LunarWeightedPathfinder.Route(nodes, cost, distanceMeters, energy, weighted, energies.ToArray());
        cancellation.ThrowIfCancellationRequested();
        CurrentRoute = replacement; DrawRoute(); return replacement;
    }

    public double3 ToGeographic(Vector3 world)
    {
        Vector3 local = georeference.transform.InverseTransformPoint(world);
        return georeference.ellipsoid.CenteredFixedToLongitudeLatitudeHeight(
            georeference.TransformUnityPositionToEarthCenteredEarthFixed(new double3(local.x, local.y, local.z)));
    }

    void DrawRoute()
    {
        if (routeLine == null)
        {
            var line = new GameObject("Planned terrain route");
            line.transform.SetParent(transform, false);
            routeLine = line.AddComponent<LineRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) { routeMaterial = new Material(shader); routeLine.sharedMaterial = routeMaterial; routeMaterial.color = Color.cyan; }
            routeLine.startColor = routeLine.endColor = Color.cyan;
            routeLine.widthMultiplier = 0.8f;
            routeLine.useWorldSpace = true;
        }
        int count = CurrentRoute.nodes.Count;
        if (routePositions == null || routePositions.Length != count) routePositions = new Vector3[count];
        routeLine.positionCount = count;
        UpdateRoutePositions();
    }

    void LateUpdate()
    {
        if (CurrentRoute == null || routeLine == null) return;
        if (!routeEcefMatrix.Equals(georeference.ecefToLocalMatrix) ||
            !routeWorldMatrix.Equals(georeference.transform.localToWorldMatrix))
            UpdateRoutePositions();
    }

    void UpdateRoutePositions()
    {
        routeEcefMatrix = georeference.ecefToLocalMatrix;
        routeWorldMatrix = georeference.transform.localToWorldMatrix;
        for (int i = 0; i < routePositions.Length; i++)
            routePositions[i] = WorldPosition(CurrentRoute.nodes[i].position, 1);
        routeLine.SetPositions(routePositions);
    }
    void OnDisable() { ClearRoute(); }
    void OnDestroy() { pending?.Dispose(); if (routeMaterial != null) Destroy(routeMaterial); }
}
