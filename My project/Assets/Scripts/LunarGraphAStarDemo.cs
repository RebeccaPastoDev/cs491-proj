using System;
using CesiumForUnity;
using Unity.Mathematics;
using UnityEngine;

// Combined terrain route replay, with opt-in experimental Rigidbody locomotion.
[DefaultExecutionOrder(-1000)]
public class LunarGraphAStarDemo : MonoBehaviour
{
    public float replaySpeedMetersPerSecond = 10;
    public bool loop = true;
    public bool usePhysicsMotion;
    public bool baseCampToWaterTank;
    public Transform DeparturePoint { get; private set; }
    LunarGroundedDrive groundedDrive;
    public bool startInOverview = true;
    [Range(30, 200)] public float overviewSize = 85;
    LunarMissionRoutePlanner planner;
    LunarWeightedPathfinder.Route route;
    LunarWeightedPathfinder.Route edgeRoute;
    int edgeSegment;
    LunarEdge currentEdge;
    static readonly Vector3 OverviewOffset = new Vector3(0, 260, -180);
    Rigidbody body;
    MecanumRoverController controller;
    Camera overview, roverCamera;
    CesiumCameraManager terrainCameras;
    bool originalUseMainCamera, originalUseSceneViewCamera;
    bool overviewMode;
    float cameraDistance = 8, cameraHeight = 4;
    double consumedWh;
    int alignedGroups;
    Vector3 originalPosition;
    Quaternion originalRotation;
    bool originalKinematic, originalControllerEnabled;
    float clearance = 1;
    int segment;
    double segmentTravel, traveled;
    float loopDelay;
    bool running, initialized, replanning;
    float nextObstacleCheck;
    public int ReplanCount { get; private set; }
    public float BatteryCapacityWh => planner != null ? planner.batteryCapacityWh : 250;
    public LunarWeightedPathfinder.Route ActiveRoute => route;
    public LunarMissionRoutePlanner Planner => planner;
    string status = "Sampling lunar terrain for A*…";
    public int CompletedRuns { get; private set; }
    public string Status => running && planner?.NextStop is string stop ? $"Driving to {stop}" : status;
    public bool Ready => route != null;
    public bool CanAssignMission => overview != null;

    void Awake()
    {
        foreach (var receiver in FindObjectsByType<RoverROSTelemetryReceiver>(FindObjectsSortMode.None)) receiver.enabled = false;
        foreach (var connection in FindObjectsByType<Unity.Robotics.ROSTCPConnector.ROSConnection>(FindObjectsSortMode.None))
        { connection.ConnectOnStart = false; connection.Disconnect(); connection.enabled = false; }
    }

    async void Start()
    {
        try
        {
            await System.Threading.Tasks.Task.Yield();
            if (this == null) return;
            Application.runInBackground = true;
            foreach (var behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string type = behaviour.GetType().Name;
                if (type == "RoverPhysicsDiagnostic" || type == "ROSConnection" || type == "RoverTCPServer") behaviour.enabled = false;
            }
            planner = FindFirstObjectByType<LunarMissionRoutePlanner>();
            if (planner == null) throw new InvalidOperationException("Mission planner missing from demo scene.");
            planner.ResolveSceneReferences();
            if (planner.rover == null) throw new InvalidOperationException("Demo rover is missing.");
            originalPosition = planner.rover.position;
            originalRotation = planner.rover.rotation;
            if (baseCampToWaterTank)
            {
                DeparturePoint = new GameObject("Base Camp departure").transform;
                DeparturePoint.SetParent(planner.georeference.transform, false);
                DeparturePoint.position = originalPosition;
            }
            body = planner.rover.GetComponent<Rigidbody>();
            controller = planner.rover.GetComponent<MecanumRoverController>();
            originalControllerEnabled = controller != null && controller.enabled;
            originalKinematic = body != null && body.isKinematic;
            foreach (var renderer in planner.rover.GetComponentsInChildren<Renderer>())
                clearance = Mathf.Max(clearance, originalPosition.y - renderer.bounds.min.y + 0.3f);
            initialized = true;
            if (controller != null) controller.enabled = false;
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                body.isKinematic = true;
            }
            overviewMode = startInOverview;
            SetupRoverCamera();
            status = "Aligning the updated lunar environment…";
            alignedGroups = await LunarCombinedEnvironment.AlignAsync(planner);
            if (this == null || !isActiveAndEnabled) return;
            if (baseCampToWaterTank)
            {
                if (planner.waterDock == null)
                    throw new InvalidOperationException("The Water Tank dock marker is missing.");

                var departureLocation = planner.ToGeographic(DeparturePoint.position);
                using var cancellation = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(60));
                var samples = await planner.GetComponent<CombinedDemoTerrainSampler>().SampleAsync(
                    new[] { departureLocation }, cancellation.Token);
                if (this == null || !isActiveAndEnabled) return;
                if (!math.all(math.isfinite(samples[0])))
                    throw new InvalidOperationException("Base Camp terrain could not be sampled.");
                planner.rover.position = planner.WorldPosition(samples[0], clearance);
                DeparturePoint.position = planner.rover.position;
                Physics.SyncTransforms();
            }
            else
            {
                status = "Planning a route on the lunar terrain…";
                route = await planner.PlanLocalDemoAsync();
            }
            if (this == null || !isActiveAndEnabled) return;
            var view = new GameObject("A Star Demo Overview");
            view.transform.SetParent(transform, false);
            overview = view.AddComponent<Camera>();
            overview.depth = 100;
            overview.nearClipPlane = 0.3f;
            overview.farClipPlane = 30000;
            overview.clearFlags = CameraClearFlags.SolidColor;
            overview.backgroundColor = new Color(0.015f, 0.018f, 0.025f);
            overview.orthographic = true;
            overview.orthographicSize = overviewSize;
            overview.transform.rotation = Quaternion.LookRotation(-OverviewOffset);
            SwitchView(overviewMode);
            if (baseCampToWaterTank)
            {
                loop = false;
                var start = planner.rover.position;
                var dock = planner.waterDock.position;
                overviewSize = Mathf.Max(30, Vector3.Distance(start, dock) / 2 + 15);
                PositionOverview((start + dock) / 2);
                status = "At Base Camp — choose a mission in Planning";
                Debug.Log("ROVER_WAITING_AT_BASE_CAMP: Ready to assign a mission in Planning.", this);
                return;
            }
            Restart();
            Debug.Log($"A_STAR_DEMO_READY: {route.nodes.Count} nodes; {route.distanceMeters:F1} m; weighted cost {route.cost:F1}; C# A* energy {route.energyWh:F3} Wh; obstacle edges {planner.BlockedObstacleEdges}", this);
        }
        catch (Exception error)
        {
            status = "Demo unavailable: " + error.Message;
            Debug.LogWarning(status, this);
            RestoreRover();
        }
    }

    public void Restart()
    {
        if (route == null) return;
        segment = 0; segmentTravel = traveled = consumedWh = 0; loopDelay = 0;
        planner.ResetMissionStops();
        if (baseCampToWaterTank)
        {
            var bounds = new Bounds(planner.WorldPosition(route.nodes[0].position), Vector3.zero);
            foreach (var node in route.nodes) bounds.Encapsulate(planner.WorldPosition(node.position));
            overviewSize = Mathf.Max(30, bounds.extents.magnitude + 15);
        }
        running = true; status = "A* route replay running";
        PlaceRover(route.nodes[0].position);
        planner.MarkReached(route.nodes[0]);
        if (usePhysicsMotion) SetPhysicsMotion(true);
    }
    void Update()
    {
        HandleViewKeys();
        if (route == null) return;
        if (!running)
        {
            if (loopDelay > 0) { loopDelay -= Time.deltaTime; if (loopDelay <= 0) Restart(); }
            return;
        }
        if (Time.unscaledTime >= nextObstacleCheck && segment < route.nodes.Count - 1)
        {
            nextObstacleCheck = Time.unscaledTime + 0.2f;
            Physics.SyncTransforms();
            if (!CheckNextSegment()) return;
        }
        if (usePhysicsMotion) return;
        double advance = replaySpeedMetersPerSecond * Time.deltaTime;
        while (advance > 0 && segment < route.nodes.Count - 1)
        {
            var a = route.nodes[segment]; var b = route.nodes[segment + 1];
            var edge = CurrentEdge();
            if (edge == null || !edge.traversable) { running = false; status = "Route contains an invalid edge"; return; }
            double distance = Math.Max(0.0001, edge.horizontalDistance);
            double amount = Math.Min(advance, distance - segmentTravel);
            segmentTravel += amount; traveled += amount; advance -= amount;
            if (segment < route.segmentEnergyWh.Length) consumedWh += route.segmentEnergyWh[segment] * amount / distance;
            var previousPosition = planner.rover.position;
            PlaceRover(math.lerp(a.position, b.position, segmentTravel / distance));
            if (controller != null)
                controller.RollWheelMeshes(Vector3.Distance(previousPosition, planner.rover.position));
            if (segmentTravel >= distance - 0.000001)
            {
                segment++;
                segmentTravel = 0;
                planner.MarkReached(route.nodes[segment]);
                if (segment < route.nodes.Count - 1 && !CheckNextSegment()) return;
            }
        }
        if (segment >= route.nodes.Count - 1)
        {
            running = false; CompletedRuns++;
            status = "A* replay complete";
            if (loop) loopDelay = 3;
            Debug.Log($"A_STAR_DEMO_COMPLETE: run {CompletedRuns}, {traveled:F1} m, weighted cost {route.cost:F1}", this);
        }
    }

    bool CheckNextSegment()
    {
        var ground = planner.rover.position - Vector3.up * clearance;
        if (planner.SegmentIsClear(ground, planner.WorldPosition(route.nodes[segment + 1].position))) return true;
        ReplanForObstacle();
        return false;
    }

    async void ReplanForObstacle()
    {
        if (replanning || route == null) return;
        running = false; replanning = true;
        if (groundedDrive != null) groundedDrive.Hold();
        status = "Obstacle ahead — stopped, replanning";
        double spent = consumedWh;
        try
        {
            var replacement = await planner.ReplanCachedAsync(route.nodes[route.nodes.Count - 1], BatteryCapacityWh - spent);
            if (this == null || !isActiveAndEnabled) return;
            route = replacement; segment = 0; segmentTravel = traveled = 0; consumedWh = spent;
            ReplanCount++; running = true; status = "Following replanned A* route";
            Debug.Log($"DYNAMIC_REPLAN_PASS: {route.nodes.Count} points, remaining energy {route.energyWh:F3} Wh, already consumed {spent:F3} Wh.");
        }
        catch (Exception error) { status = "Stopped safely: " + error.Message; Debug.LogWarning(status); }
        finally { replanning = false; }
    }

    void PlaceRover(double3 position)
    {
        var world = planner.WorldPosition(position, clearance);
        if (segment < route.nodes.Count - 1)
        {
            var forward = planner.WorldPosition(route.nodes[segment + 1].position, clearance) - world;
            if (forward.sqrMagnitude > 0.01f) planner.rover.rotation = Quaternion.LookRotation(forward, Vector3.up);
        }
        planner.rover.position = world;
    }

    void PositionOverview(Vector3 center)
    {
        var position = center + OverviewOffset;
        if (overview.transform.position != position) overview.transform.position = position;
    }
    void SetupRoverCamera()
    {
        Bounds bounds = new Bounds(planner.rover.position, Vector3.one);
        foreach (var renderer in planner.rover.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
        cameraDistance = Mathf.Clamp(bounds.extents.magnitude * 1.8f, 6, 25);
        cameraHeight = Mathf.Clamp(bounds.size.y + 2, 4, 12);
        foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None)) camera.enabled = false;
        foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) listener.enabled = false;
        // Keep the original desktop HUD; hide only world-space VR panels in the desktop demonstration.
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (canvas.renderMode == RenderMode.WorldSpace) canvas.enabled = false;
        var teamHud = GameObject.Find("MissionControlData")?.GetComponent<Canvas>();
        if (teamHud != null) teamHud.enabled = true;
        var view = new GameObject("Combined Rover Follow Camera");
        view.transform.SetParent(transform, false);
        roverCamera = view.AddComponent<Camera>();
        roverCamera.depth = 101; roverCamera.fieldOfView = 65; roverCamera.enabled = true;
        roverCamera.nearClipPlane = 0.1f; roverCamera.farClipPlane = 30000;
        roverCamera.clearFlags = CameraClearFlags.SolidColor;
        roverCamera.backgroundColor = new Color(0.008f, 0.01f, 0.018f);
        view.AddComponent<AudioListener>();
        var moonTiles = planner.GetComponent<CombinedDemoTerrainSampler>().moonTiles;
        if (moonTiles != null)
        {
            terrainCameras = CesiumCameraManager.GetOrCreate(moonTiles.gameObject);
            originalUseMainCamera = terrainCameras.useMainCamera;
            originalUseSceneViewCamera = terrainCameras.useSceneViewCameraInEditor;
            terrainCameras.useMainCamera = false;
            terrainCameras.useSceneViewCameraInEditor = false;
            terrainCameras.additionalCameras.Add(roverCamera);
        }
        UpdateRoverCamera();
    }
    void UpdateRoverCamera()
    {
        if (roverCamera == null || !roverCamera.enabled || planner == null || planner.rover == null) return;
        Vector3 forward = Vector3.ProjectOnPlane(planner.rover.forward, Vector3.up).normalized;
        roverCamera.transform.position = planner.rover.position - forward * cameraDistance + Vector3.up * cameraHeight;
        roverCamera.transform.LookAt(planner.rover.position + forward * 10 + Vector3.up * 1.5f);
    }
    void LateUpdate()
    {
        if (!overviewMode) UpdateRoverCamera();
        else if (overview != null && route != null)
            PositionOverview(planner.WorldPosition(route.nodes[route.nodes.Count / 2].position));
    }
    public void SwitchView(bool showOverview)
    {
        overviewMode = showOverview;
        if (overview != null) overview.enabled = showOverview;
        if (roverCamera != null) roverCamera.enabled = !showOverview;
        if (terrainCameras != null)
        {
            terrainCameras.additionalCameras.Remove(overview);
            terrainCameras.additionalCameras.Remove(roverCamera);
            var activeCamera = showOverview ? overview : roverCamera;
            if (activeCamera != null) terrainCameras.additionalCameras.Add(activeCamera);
        }

        if (!showOverview) UpdateRoverCamera();
    }
    public float ActualSpeed => usePhysicsMotion && groundedDrive != null ? groundedDrive.Speed : running ? replaySpeedMetersPerSecond : 0;
    public float PhysicsDistance => groundedDrive != null ? groundedDrive.DistanceDriven : 0;
    public void SetPhysicsMotion(bool enabled)
    {
        usePhysicsMotion = enabled;
        if (body == null) return;
        if (enabled)
        {
            if (groundedDrive == null) groundedDrive = planner.rover.GetComponent<LunarGroundedDrive>() ?? planner.rover.gameObject.AddComponent<LunarGroundedDrive>();
            groundedDrive.Initialize(body, controller);
        }
        else { if (groundedDrive != null) groundedDrive.Hold(); body.isKinematic = true; }
    }
    void FixedUpdate()
    {
        if (!usePhysicsMotion || groundedDrive == null || route == null || !running || replanning || segment >= route.nodes.Count - 1) return;
        var a = route.nodes[segment]; var b = route.nodes[segment + 1];
        var start = planner.WorldPosition(a.position, clearance);
        var target = planner.WorldPosition(b.position, clearance);
        var edge = CurrentEdge();
        if (edge == null || !edge.traversable)
        {
            groundedDrive.Hold();
            running = false;
            status = "Route contains an invalid edge";
            return;
        }
        double edgeDistance = edge.horizontalDistance;
        float expectedGround = Mathf.Lerp(start.y, target.y, (float)(segmentTravel / Math.Max(.001, edgeDistance))) - clearance;
        if (!groundedDrive.Drive(target, Mathf.Min(replaySpeedMetersPerSecond, 3), expectedGround)) { status = "Waiting for detailed terrain collision"; return; }
        status = "Rigidbody route following";
        var axis = Vector3.ProjectOnPlane(target - start, Vector3.up);
        double progress = axis.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(Vector3.ProjectOnPlane(planner.rover.position - start, Vector3.up), axis) / axis.sqrMagnitude) * edgeDistance : edgeDistance;
        bool arrived = Vector3.ProjectOnPlane(target - planner.rover.position, Vector3.up).magnitude < 0.7f;
        if (arrived) progress = edgeDistance;
        double advance = Math.Max(0, progress - segmentTravel);
        segmentTravel += advance; traveled += advance;
        if (segment < route.segmentEnergyWh.Length) consumedWh += route.segmentEnergyWh[segment] * advance / edgeDistance;
        if (arrived) { segment++; segmentTravel = 0; planner.MarkReached(route.nodes[segment]); }
        if (segment >= route.nodes.Count - 1)
        {
            groundedDrive.Hold(); running = false; CompletedRuns++; status = "Rigidbody route complete";
            Debug.Log($"PHYSICS_ROUTE_COMPLETE: {PhysicsDistance:F1} m actual Rigidbody travel.");
        }
    }
    public double RouteDistance => route?.distanceMeters ?? 0;
    public int WaypointCount => route?.nodes.Count ?? 0;
    public double WeightedCost => route?.cost ?? 0;
    public double EstimatedEnergyWh => route?.energyWh ?? 0;
    public double ConsumedEnergyWh => consumedWh;
    public double TraveledMeters => traveled;
    public bool IsRunning => running;
    public bool IsReplanning => replanning;
    public int BlockedObstacleEdges => planner?.BlockedObstacleEdges ?? 0;
    public double CurrentSlopeDegrees => CurrentEdge()?.slopeDegrees ?? 0;

    LunarEdge CurrentEdge()
    {
        if (route == null || segment >= route.nodes.Count - 1) return null;
        if (edgeRoute == route && edgeSegment == segment) return currentEdge;
        edgeRoute = route;
        edgeSegment = segment;
        var target = route.nodes[segment + 1];
        currentEdge = route.nodes[segment].edges.Find(edge => edge.destination == target);
        return currentEdge;
    }
    public void ResumePlayback()
    {
        if (route == null) return;
        if (segment >= route.nodes.Count - 1) { Restart(); return; }
        running = true; loopDelay = 0; status = "A* route replay running";
    }
    public void PausePlayback() { if (groundedDrive != null) groundedDrive.Hold(); running = false; loopDelay = 0; status = "Paused"; }
    public void ResetPlayback()
    {
        if (route == null) return;
        Restart(); PausePlayback(); status = "Ready — press Start";
    }
    public void ClearPlaybackRoute()
    {
        PausePlayback();
        route = null;
        edgeRoute = null;
        currentEdge = null;
        status = "Waiting for an assigned route";
    }
    public void UseMissionRoute(LunarWeightedPathfinder.Route missionRoute)
    {
        PausePlayback(); loop = false; route = missionRoute; ResetPlayback();
    }
    void HandleViewKeys()
    {
        if (Input.GetKeyDown(KeyCode.V)) SwitchView(false);
        if (Input.GetKeyDown(KeyCode.O)) SwitchView(true);
        if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) overviewSize = Mathf.Max(30, overviewSize / 1.3f);
        if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) overviewSize = Mathf.Min(200, overviewSize * 1.3f);
        if (overview != null && overview.orthographicSize != overviewSize) overview.orthographicSize = overviewSize;
    }
    void RestoreRover()
    {
        if (!initialized || planner == null || planner.rover == null) return;
        planner.rover.SetPositionAndRotation(originalPosition, originalRotation);
        if (body != null) body.isKinematic = originalKinematic;
        if (controller != null) controller.enabled = originalControllerEnabled;
    }
    void OnDisable()
    {
        running = false;
        if (terrainCameras != null)
        {
            terrainCameras.additionalCameras.Remove(overview);
            terrainCameras.additionalCameras.Remove(roverCamera);
            terrainCameras.useMainCamera = originalUseMainCamera;
            terrainCameras.useSceneViewCameraInEditor = originalUseSceneViewCamera;
        }
        if (planner != null) planner.ClearRoute();
        RestoreRover();
    }
}
