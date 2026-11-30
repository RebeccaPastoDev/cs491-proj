# Unity Scripts Reference

## Overview

This page provides a reference for the scripts used throughout the Lunar Rover Digital Twin project. The scripts are organized by functionality to help future developers understand the software structure, locate important components, and maintain or extend the system.

The reference is divided into six categories covering user interface functionality, telemetry, rover movement, communication, environment utilities, and Python middleware.

---

## 1. HUD and Mission Control

This category contains scripts responsible for the rover's user interface, mission planning, mission progress, and HUD navigation. These components support interaction through the desktop and VR interfaces.

??? note "View HUD and Mission Control Scripts"

    | Script | Description |
    |---|---|
    | `MissionController.cs` | Manages mission state, task assignments, and mission progress. |
    | `MissionPlanningUI.cs` | Handles mission task selection and synchronizes mission-planning controls between desktop and VR interfaces. |
    | `RoverStatusUI.cs` | Displays rover status and provides mission controls such as Start, Pause, and Reset. |
    | `SwitchHUDPage.cs` | Controls navigation between different HUD pages. |
    | `HUDMonitoringUI.cs` | Displays rover telemetry and monitoring information through the user interface. |

## 2. Telemetry and Environmental Monitoring

These scripts collect and manage rover telemetry and environmental information. They support monitoring the rover's surroundings and presenting important status information through the user interface.

??? note "View Telemetry and Environmental Monitoring Scripts"

    | Script | Description |
    |---|---|
    | `ROSHUD.cs` | Displays rover telemetry, including position, speed, heading, and battery voltage. |
    | `RoverTerrainMonitor.cs` | Monitors terrain information around the rover. |
    | `RoverObstacleMonitor.cs` | Monitors obstacles in the rover's environment. |
    | `RoverWarningManager.cs` | Manages warnings related to rover status and environmental conditions. |

## 3. Rover Movement and Physics

This category contains scripts responsible for rover movement, physics behavior, and safe positioning within the Unity environment.

??? note "View Rover Movement and Physics Scripts"

    | Script | Description |
    |---|---|
    | `MecanumRoverController.cs` | Controls rover movement using a mecanum wheel configuration. |
    | `RoverTelemetryMotion.cs` | Uses telemetry information to update rover motion in the Unity environment. |
    | `RoverSpawnSafety.cs` | Helps ensure the rover is positioned safely when spawned into the environment. |

## 4. ROS and Communication Integration

These scripts support communication between Unity and the rover's ROS-based software components. They help exchange commands and telemetry between the virtual environment and external rover systems.

??? note "View ROS and Communication Scripts"

    | Script | Description |
    |---|---|
    | `UnityBridgeClient.cs` | Handles communication between Unity and the middleware bridge. |
    | `RoverROSTelemetryReceiver.cs` | Receives rover telemetry from ROS and makes it available to Unity. |
    | `RoverTCPServer.cs` | Provides TCP communication functionality for exchanging data with external components. |

## 5. Base Camp and Environment Utilities

This category contains supporting scripts used to manage elements of the lunar environment and base camp.

??? note "View Base Camp and Environment Utility Scripts"

    | Script | Description |
    |---|---|
    | `BaseCampSize.cs` | Manages or configures the size of the base camp environment. |

## 6. Python Middleware and Recorded Playback

These Python scripts support communication between Unity and external rover systems, mission validation, and playback of recorded data.

??? note "View Python Middleware and Playback Scripts"

    | Script | Description |
    |---|---|
    | `unity_bridge.py` | Provides middleware communication between Unity and external rover components. |
    | `unity_bridge_playback.py` | Supports playback of previously recorded rover or mission data. |
    | `mission_validator.py` | Validates mission information before it is processed by the system. |

---

## Maintenance and Development Notes

When maintaining or extending the project, developers should:

- Review the relevant script category before modifying existing functionality.
- Check dependencies between Unity scripts, ROS communication, and Python middleware.
- Keep desktop and VR interfaces synchronized when modifying shared HUD or mission-planning functionality.
- Update this reference whenever scripts are added, removed, or reassigned.
- Verify script descriptions against the current implementation before relying on them for development.

This reference is intended to help future developers navigate the codebase, understand the responsibilities of its major scripts, and identify where changes should be made.