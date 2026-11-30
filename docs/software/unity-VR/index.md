# Virtual Reality (VR) Subsystem

## 1. Overview

The Virtual Reality (VR) subsystem is part of the Lunar Rover Digital Twin project. It provides an immersive environment for visualizing the lunar surface, monitoring rover telemetry, and interacting with mission-planning features.

The VR interface allows users to observe the digital rover within the simulated lunar environment and access mission-management functionality through VR controllers. It shares mission-planning and monitoring functionality with the desktop interface, maintaining consistency across both platforms.

This document describes the VR architecture, Unity implementation, interface components, integration with the rover system, and maintenance considerations for future developers.

## 2. Hardware and Software

The VR subsystem uses the following hardware and software:

| Component | Description |
|---|---|
| Meta Quest 3S | VR headset used for immersive visualization and interaction. |
| Meta Horizon Link | Connects the VR headset to the Windows workstation. |
| Unity 6000.4.0f1 | Primary development environment. |
| OpenXR | Provides communication between Unity and supported VR hardware. |
| XR Interaction Toolkit | Manages controller input, tracking, and UI interaction. |
| Cesium for Unity | Provides the lunar terrain environment. |

OpenXR and the XR Interaction Toolkit provide the foundation for headset tracking, controller interaction, and VR interface functionality.

## 3. VR System Architecture

The VR subsystem connects the Unity lunar environment, XR components, user interface, and mission-management functionality.

The main components include:

- **Unity Lunar Environment:** Provides the simulated lunar terrain, rover, and environmental objects.
- **XR Origin:** Defines the VR user's position and tracking configuration.
- **XR Camera:** Provides the first-person viewpoint of the lunar environment.
- **OpenXR:** Provides the interface between Unity and the VR hardware.
- **XR Interaction Toolkit:** Supports controller input and interactive UI elements.
- **VR HUD:** Displays rover telemetry and monitoring information.
- **Mission Planning UI:** Provides access to mission tasks and assignment controls.

The XR Origin is positioned within the rover hierarchy, allowing the VR viewpoint to move alongside the digital rover.

The desktop and VR interfaces use separate Canvas configurations while sharing underlying mission state and monitoring functionality.

## 4. Unity Scene and XR Configuration

The VR environment is developed within the Unity lunar environment, using the project scene and its existing terrain and rover assets.

The XR Origin manages the user's position and camera tracking within the virtual environment.

The XR configuration includes:

| Component | Responsibility |
|---|---|
| XR Origin | Manages player position and camera tracking. |
| XR Camera | Displays the environment from the user's viewpoint. |
| VR Controllers | Support interaction with interface elements. |
| XR Ray Interactor | Allows controller-based selection of UI elements. |
| OpenXR | Provides VR hardware compatibility. |

The VR camera and desktop camera maintain separate viewing configurations. Changes to one camera should be checked against the other to avoid unintended effects on either experience.

The lunar environment includes terrain and project assets such as the rover, rocks, solar panels, and station elements.

## 5. VR Heads-Up Display (HUD)

The VR HUD provides rover information within the virtual environment, allowing users to monitor the rover without leaving the VR experience.

The HUD displays the following telemetry:

| Telemetry | Description |
|---|---|
| Position | Rover X, Y, and Z coordinates. |
| Speed | Rover movement speed in meters per second. |
| Heading | Rover direction in degrees. |
| Battery | Rover battery voltage. |

The `ROSHUD.cs` script manages the information displayed by the VR HUD.

When telemetry is available, the corresponding values are displayed. If information is unavailable, the interface displays `N/A` rather than presenting missing information as valid telemetry.

The VR HUD uses a World Space Canvas, allowing the interface to exist within the virtual environment rather than functioning as a traditional screen overlay.

## 6. Shared HUD Architecture

The desktop and VR interfaces use the same `HUD CONTENT` prefab. This shared architecture reduces duplicated UI logic and allows interface modifications to be maintained across both platforms.

Both interfaces share mission state and monitoring data to maintain consistent information. However, each interface maintains its own Canvas configuration and page navigation.

The following scripts support the shared HUD functionality:

| **Script** | **Responsibility** |
|---|---|
| `MissionController.cs` | Manages mission state, task assignment, and progress. |
| `MissionPlanningUI.cs` | Handles mission task selection and synchronization between desktop and VR. |
| `RoverStatusUI.cs` | Updates rover status and mission control buttons. |
| `SwitchHUDPage.cs` | Handles navigation between HUD pages independently for each interface. |
| `HUDMonitoringUI.cs` | Displays telemetry and monitoring information on both interfaces. |
| `ROSHUD.cs` | Manages rover telemetry displayed in the HUD. |

The desktop HUD uses a Screen Space Canvas, while the VR HUD uses a World Space Canvas. Both interfaces share the underlying mission and monitoring functionality while maintaining their respective display configurations.

References to shared scene components, including the Mission Controller and monitoring scripts, must be assigned to each HUD instance because prefab assets cannot directly reference external scene objects.

## 7. VR Controller and Mission Planning Interaction

The VR interface allows users to interact with mission-planning features through VR controllers.

The XR Ray Interactor and Tracked Device Graphic Raycaster support controller-based interaction with buttons, toggles, and HUD navigation.

The mission-planning interface includes four available tasks:

- Find Water
- Collect Water
- Deposit Water
- Return to Base

The `MissionPlanningUI.cs` script connects the desktop and VR task toggles. When a task is selected through either interface, the corresponding selection is synchronized with the other interface.

The interface also includes:

- An assigned-tasks display.
- An Assign Mission button.
- Access to mission assignment functionality.

Users can navigate between Monitoring, Mission Planning, and Mission Progress pages to access the available information and controls.

## 8. Rover and Mission Integration

The VR subsystem is part of the larger Lunar Rover Digital Twin architecture. Its mission-planning interface connects user selections with the project's mission-management functionality.

The general workflow is:

1. The user selects a mission task through the desktop or VR interface.
2. The selected task is synchronized between both interfaces.
3. The user reviews the assigned tasks.
4. The Assign Mission button invokes the mission assignment functionality.
5. The broader mission-management and rover integration components handle the mission workflow.

The VR interface provides the visualization and interaction layer, while mission execution and physical rover control remain managed by the corresponding rover software components.

Mission selection and assignment are separate from physical movement authorization, which remains governed by the rover control architecture.

## 9. VR Testing and Validation

The VR subsystem should be validated in both the Unity Editor and the target Meta Quest 3S headset.

Important testing areas include:

| Test Area | Validation Goal |
|---|---|
| Headset Connection | Confirm the Meta Quest 3S is recognized by the XR runtime. |
| Camera Tracking | Confirm the XR Origin and camera respond correctly to headset movement. |
| Environment Visualization | Confirm lunar terrain and rover objects are visible. |
| HUD Updates | Confirm telemetry values display correctly when available. |
| Missing Telemetry | Confirm unavailable values display as `N/A`. |
| Mission Selection | Confirm task selections work in the VR interface. |
| Interface Synchronization | Confirm desktop and VR task selections remain consistent. |
| Controller Interaction | Confirm controllers can interact with HUD elements. |
| Mission Assignment | Confirm the Assign Mission button invokes the intended function. |

Testing should account for differences between desktop simulation and actual headset operation. A feature working in the Unity Editor does not automatically establish that it works correctly on the Meta Quest 3S.

## 10. Maintenance and Configuration

Future developers should consider the following when modifying or maintaining the VR subsystem:

- Modify the shared `HUD CONTENT` prefab when updating common interface elements.
- Maintain separate Screen Space and World Space Canvas configurations for desktop and VR.
- Verify references to the Mission Controller and monitoring scripts on each HUD instance.
- Ensure the VR Canvas retains its World Space configuration and assigned event camera.
- Verify that the Tracked Device Graphic Raycaster is configured correctly.
- Ensure XR controllers have UI interaction enabled.
- Check XR Origin and camera positioning when modifying the rover hierarchy.
- Verify that shared mission state remains synchronized between desktop and VR.

Changes to shared scripts should be tested in both interfaces to prevent unintended differences in functionality.

## 11. Future Development

Potential improvements to the VR subsystem include:

- Improving HUD layout, readability, and positioning.
- Adding more interactive lunar environment elements.
- Improving controller-based navigation and object interaction.
- Expanding rover telemetry visualization.
- Improving mission progress and status feedback.
- Adding additional visual feedback when missions are selected or assigned.
- Conducting additional testing on the Meta Quest 3S.
- Improving integration between the VR interface, UnityBridge, and the broader rover software architecture.

These improvements can make the VR environment more interactive, informative, and useful for lunar rover mission visualization.