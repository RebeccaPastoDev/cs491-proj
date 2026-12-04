# JACK FINAL Unity demo

## Start from a fresh checkout

1. Install Unity **6000.4.0f1** through Unity Hub, activate a Unity license, and install Git.
2. Clone this one branch and add the Unity project to Unity Hub.

   ```sh
   git clone --single-branch --branch JACK-FINAL https://github.com/RebeccaPastoDev/cs491-proj.git
   ```

   Add the `cs491-proj/My project` directory. Unity uses the checked-in package manifest and lockfile on first import. Allow access to Unity Package Manager, GitHub for ROS-TCP-Connector, and the Cesium registry and ion terrain service.
3. Open **Tools → Lunar Route → Start A Star Demo**. Cesium streams Moon terrain. If ion rejects the shared project access, use a read-only Cesium ion token with access to Cesium Moon asset **2684829** through the Cesium token settings.
4. In the Game view, select **Planning → Go to Water Tank → Return to Base → Assign Mission**. Leave both destinations selected for the round trip. The scene copies a boulder onto the original outbound path and plans a collision-free detour. The cyan line shows the planned route. Use **V** for rover view, **O** for overview, and **+/−** to zoom the overview.

The Water Tank mission runs inside Unity with C# A*. The desktop HUD shows route progress and estimated energy. Unity runs the simulation and its desktop HUD by itself. The Python planner, ROS 2 bridge, physical rover, and Qt interface are optional.

## Team navigation scene

`Assets/Scenes/LunarSouthPole_Cesium.unity` includes the merged team HUD, Dinh’s mecanum controller, and Nick’s autonomous waypoint follower. In Play mode, run **Sample Moon Terrain** from the Lunar Terrain Sampler component’s context menu. The Lunar Waypoint Follower component has **Place Rover At Path Start** and **Start Following A* Path** context-menu actions for the team’s fixed-goal test.

## Optional tools

- [ROS 2 integration and simulated backend](RoverIntegration/README.md)
- [Unity WebSocket bridge](UnityBridge/README.md)
- [Qt operator interface](Qt-ROS2-Framework/README.md)
- [Standalone control arbiter](control-arbitor/README.md)

Run the standalone Python A* tests with Python 3:

```sh
python3 -m unittest discover -s 'My project/Assets/StreamingAssets/AStarPlanner'
```
