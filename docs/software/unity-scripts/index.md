# Unity Scripts Reference

## Overview

This page provides a reference for the scripts used throughout the Lunar Rover Digital Twin project. The scripts are organized by functionality to help developers understand the responsibilities of each component and locate the code needed when maintaining or extending the system.

The categories cover HUD and mission control, telemetry and environmental monitoring, rover movement and physics, ROS communication, base camp utilities, and Python middleware.

## 1. HUD and Mission Control

This category contains scripts responsible for the user interface, mission planning, rover status, and HUD navigation.

<details>
<summary><strong>View HUD and Mission Control Scripts</strong></summary>

| Script | Description |
|---|---|
| `MissionController.cs` | Manages mission state, task assignments, and mission progress. |
| `MissionPlanningUI.cs` | Handles mission task selection and synchronizes mission-planning controls between desktop and VR interfaces. |
| `RoverStatusUI.cs` | Displays rover status and provides mission controls such as Start, Pause, and Reset. |
| `SwitchHUDPage.cs` | Controls navigation between different HUD pages. |
| `HUDMonitoringUI.cs` | Displays rover telemetry and monitoring information through the user interface. |

</details>

## 2. Telemetry and Environmental Monitoring

These scripts collect and manage rover telemetry and environmental information. They support monitoring the rover's surroundings and communicating important status information to the user.

<details>
<summary><strong>View Telemetry and Environmental Monitoring Scripts</strong></summary>

| Script | Description |
|---|---|
| `ROSHUD.cs` | Displays rover telemetry, including position, speed, heading, and battery voltage. |
| `RoverTerrainMonitor.cs` | Monitors terrain information around the rover. |
| `RoverObstacleMonitor.cs` | Monitors obstacles in the rover's environment. |
| `RoverWarningManager.cs` | Manages warnings related to rover status and environmental conditions. |

</details>

## 3. Rover Movement and Physics

This category contains scripts responsible for rover movement, physics behavior, and safe positioning within the Unity environment.

<details>
<summary><strong>View Rover Movement and Physics Scripts</strong></summary>

| Script | Description |
|---|---|
| `MecanumRoverController.cs` | Controls rover movement using a mecanum wheel configuration. |
| `RoverTelemetryMotion.cs` | Uses telemetry information to update rover motion in the Unity environment. |
| `RoverSpawnSafety.cs` | Helps ensure the rover is positioned safely when spawned into the environment. |

</details>

## 4. ROS and Communication Integration

These scripts support communication between Unity and the rover's ROS-based software components. They help transfer commands and telemetry between the virtual environment and the physical rover system.

<details>
<summary><strong>View ROS and Communication Scripts</strong></summary>

| Script | Description |
|---|---|
| `UnityBridgeClient.cs` | Handles communication between Unity and the middleware bridge. |
| `RoverROSTelemetryReceiver.cs` | Receives rover telemetry from ROS and makes it available to Unity. |
| `RoverTCPServer.cs` | Provides TCP communication functionality for exchanging data with external components. |

</details>

## 5. Base Camp and Environment Utilities

This category contains supporting scripts used for managing elements of the lunar environment.

<details>
<summary><strong>View Base Camp and Environment Utility Scripts</strong></summary>

| Script | Description |
|---|---|
| `BaseCampSize.cs` | Manages or configures the size of the base camp environment. |

</details>

## 6. Python Middleware and Recorded Playback

These Python scripts support communication between Unity and external rover systems, mission validation, and playback of recorded data.

<details>
<summary><strong>View Python Middleware and Playback Scripts</strong></summary>

| Script | Description |
|---|---|
| `unity_bridge.py` | Provides middleware communication between Unity and external rover components. |
| `unity_bridge_playback.py` | Supports playback of previously recorded rover or mission data. |
| `mission_validator.py` | Validates mission information before it is processed by the system. |

</details>

## Maintenance Notes

When modifying or extending the project:

- Review the relevant script category before making changes.
- Check dependencies between Unity scripts, ROS communication, and Python middleware.
- Keep desktop and VR interfaces synchronized when changing shared HUD or mission-planning functionality.
- Update this reference whenever scripts are added, removed, or reassigned.
- Verify script descriptions against the current implementation before relying on them for development.

This reference is intended to help future developers navigate the codebase and understand how the major software components are organized.