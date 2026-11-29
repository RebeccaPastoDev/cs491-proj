# Unity VR 

This section documents the virtual reality subsystem of the Lunar Rover Digital Twin project. The Unity VR environment provides an immersive interface for exploring the lunar surface, viewing rover telemetry, and interacting with mission-planning features. The system is designed to connect the virtual lunar environment with the rover's software and mission-management components.

## 1. VR System Architecture

The project uses Unity as the primary 3D visualization and VR development platform. VR functionality is designed around the Meta Quest 3S headset, using OpenXR and the XR Interaction Toolkit to support headset tracking, controller input, and interaction with the virtual environment.

The VR subsystem connects several components:

- **Unity Lunar Environment:** Provides the 3D lunar surface, rover, terrain, and environmental objects.
- **XR Origin:** Defines the user's position and viewpoint within the virtual environment.
- **OpenXR:** Provides the interface between Unity and supported VR hardware.
- **XR Interaction Toolkit:** Supports VR controller input and interactive UI elements.
- **VR HUD:** Displays rover information and telemetry.
- **Mission Planning UI:** Provides access to mission tasks and assignment controls.

These components work together to provide an immersive environment for interacting with the lunar rover simulation.

## 2. VR Headset and XR Configuration

The project targets the Meta Quest 3S headset. Unity uses OpenXR as its XR runtime interface and the XR Interaction Toolkit for VR interaction functionality.

The XR configuration includes:

| Component | Responsibility |
| --- | --- |
| Meta Quest 3S | VR display and headset tracking |
| OpenXR | XR runtime and device compatibility |
| XR Interaction Toolkit | VR controller input and interaction |
| XR Origin | Player position and camera tracking |
| XR Camera | Displays the lunar environment from the user's viewpoint |
| VR Controllers | Support interaction with VR interface elements |

The XR Origin acts as the central object for the VR user's position and camera configuration. Its camera provides the first-person view of the lunar environment.

The configuration is intended to support navigation and interaction while maintaining a consistent relationship between the user's viewpoint and the Unity scene.

## 3. VR Camera and Lunar Environment

The VR camera is managed through the XR Origin. This allows the user to experience the lunar environment from a first-person perspective rather than viewing the scene exclusively through the desktop camera.

The VR environment includes the lunar terrain and project environment assets, including rover-related objects, rocks, solar panels, and station elements.

The camera configuration should maintain appropriate clipping distances and positioning so that terrain and environmental objects remain visible during VR exploration.

The XR Origin and desktop camera are separate viewing configurations. Changes to one camera should be checked against the other to avoid unintended effects on the desktop or VR experience.

## 4. VR Heads-Up Display (HUD)

The VR Heads-Up Display provides important rover information without requiring the user to leave the virtual environment.

The HUD displays:

| Telemetry | Description |
| --- | --- |
| Position | Rover X, Y, and Z coordinates |
| Speed | Rover movement speed in meters per second |
| Heading | Rover direction in degrees |
| Battery | Rover battery voltage |

The `ROSHUD.cs` script manages the information displayed by the VR HUD.

When telemetry is available, the corresponding values are displayed in the interface. If information is unavailable, the HUD displays `N/A` rather than presenting missing information as valid telemetry.

The HUD is intended to make rover status easier to understand while the user explores the lunar environment.

## 5. VR Controller and User Interface Interaction

The VR interface is designed to provide access to mission-planning features through interactive controls.

The mission-planning interface includes the following tasks:

- Find Water
- Collect Water
- Deposit Water
- Return to Base

The `MissionPlanningUI.cs` script connects the desktop and VR task toggles. When a task is selected through either interface, the corresponding selection is synchronized with the other interface.

This shared selection behavior helps maintain consistency between the desktop and VR mission-planning interfaces.

The VR interface also includes:

- An assigned-tasks display.
- An Assign Mission button.
- Access to the mission assignment function.

These elements provide a user interface for selecting and reviewing mission tasks within the virtual environment.

## 6. Mission Planning and Rover Integration

The VR subsystem is part of the larger Lunar Rover Digital Twin project. Its mission-planning interface connects the user's selections with the project's mission-management functionality.

The overall workflow is intended to connect:

1. The user selects a mission task through the desktop or VR interface.
2. The selected task is synchronized between the interfaces.
3. The user reviews the assigned tasks.
4. The Assign Mission button invokes the mission assignment functionality.
5. The broader mission-management and rover integration components handle the mission workflow.

Mission selection and assignment should not be confused with physical rover movement authorization. Physical autonomous execution remains disabled unless separately validated and authorized by the rover control architecture.

## 7. VR Testing and Validation

VR development should be validated across both the Unity desktop environment and the target headset.

Important testing areas include:

| Test Area | Validation Goal |
| --- | --- |
| Headset connection | Confirm the Meta Quest 3S is recognized by the XR runtime |
| Camera tracking | Confirm the XR Origin and camera respond correctly to headset movement |
| Environment visualization | Confirm lunar terrain and rover objects are visible |
| HUD updates | Confirm telemetry values update when data is available |
| Missing telemetry | Confirm unavailable values display as `N/A` |
| Mission selection | Confirm task selections work in the VR interface |
| Interface synchronization | Confirm desktop and VR task selections remain consistent |
| Mission assignment | Confirm the Assign Mission button invokes the intended function |

Testing should also account for differences between desktop simulation and actual headset operation. A feature working in the Unity Editor does not automatically establish that it works correctly on the Meta Quest 3S.

## 8. Future Development

Potential improvements to the VR subsystem include:

- Improving the layout, readability, and positioning of the VR HUD.
- Adding more interactive lunar environment elements.
- Improving controller-based navigation and object interaction.
- Expanding rover telemetry visualization.
- Improving mission progress and status feedback.
- Adding additional visual feedback when missions are selected or assigned.
- Conducting additional testing on the Meta Quest 3S.
- Improving integration between the VR interface, UnityBridge, and the broader rover software architecture.

These improvements can help make the VR environment more interactive, informative, and useful for lunar rover mission visualization.