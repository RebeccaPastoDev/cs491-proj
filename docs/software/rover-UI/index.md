# Rover User Interface (UI)

The Rover User Interface (UI) provides a centralized interface for monitoring rover information and managing mission tasks within the Lunar Rover Digital Twin project. Integrated with the `LunarSouthPole_Cesium` Unity scene, the interface allows users to review rover status, monitor mission progress, select mission objectives, and submit mission requests.

The UI supports both desktop and VR interfaces, providing a consistent mission-planning experience across the two environments.

## 1. Rover UI Architecture

The Rover UI is organized around several components responsible for displaying rover information and managing mission interactions.

The primary Unity scripts include:

| Component | Responsibility |
| --- | --- |
| `RoverStatusUI.cs` | Displays rover status, position, speed, heading, and mission progress |
| `MissionPlanningUI.cs` | Manages mission task selection, assigned tasks, and mission assignment |

The interface separates rover status visualization from mission planning. This allows users to monitor rover information while interacting with mission-management features.

The desktop and VR interfaces share mission-planning functionality and synchronize selected tasks.

## 2. Rover Status Dashboard

The Rover Status interface provides information about the rover's current displayed state and mission activity.

The `RoverStatusUI.cs` script manages the status information displayed in the interface.

| Display element | Description |
| --- | --- |
| Status | Indicates whether the rover is Online or in Standby |
| Position | Displays the rover's X, Y, and Z coordinates |
| Speed | Displays rover speed in meters per second |
| Heading | Displays the rover's direction in degrees |
| Mission Progress | Displays the current mission state |

When the interface initializes, the rover status is set to Standby and mission progress is set to Not Started.

These values represent the initial UI state and should not be interpreted as confirmation of a physical rover connection.

The status dashboard currently supports the display of rover information using the available Unity application data. Full live telemetry integration through UnityBridge remains a future development task.

## 3. Mission Controls

The mission controls provide options for managing the rover's mission workflow within the Unity environment.

Three primary controls are available:

### Start Mission

The Start Mission button starts the Unity rover mission workflow, changes the displayed rover status to Online, and updates mission progress to In Progress.

### Pause Mission

The Pause Mission button pauses the Unity rover mission workflow, changes the displayed rover status to Standby, and updates mission progress to Paused.

### Reset Mission

The Reset Mission button stops rover movement, returns the rover to its configured starting position and rotation, and resets mission progress to Not Started.

These controls manage the Unity application's rover and mission state. They should not be confused with the physical rover's independent movement authorization or emergency-stop mechanisms.

## 4. Mission Planning Interface

The `MissionPlanningUI.cs` script provides the interface for selecting and assigning rover mission tasks.

The system currently supports four mission objectives:

| Mission task | Description |
| --- | --- |
| Find Water | Identifies the water-search objective |
| Collect Water | Selects the water collection objective |
| Deposit Water at Tank | Selects the water delivery objective |
| Return to Base | Selects the return-to-base objective |

Users can select individual tasks through the mission-planning interface. Selected tasks appear in the Assigned Tasks section.

When no tasks have been selected, the interface displays:

`No tasks selected.`

This provides clear feedback about the current mission selection before assignment.

## 5. Route Overview and Mission Progress

The Route Overview provides a visual summary of the planned destinations associated with the selected mission tasks.

Depending on the selected objectives, the route can include:

- **Base Camp:** Starting or return destination for the rover.
- **Water Search Area:** Destination associated with locating water.
- **Water Collection Site:** Location associated with the collection objective.
- **Water Tank:** Destination associated with depositing collected water.

The Mission Progress section provides an interface for displaying mission status and updates.

A page switcher allows the application to display the mission progress page after a mission is submitted.

The route overview represents the planned mission destinations. It should not be interpreted as proof that the rover has physically completed each destination.

## 6. Mission Assignment and Communication

The Assign Mission button prepares and submits a mission request using the selected tasks and associated route information.

Before submission, the application performs connection and test-mode validation.

The mission assignment workflow includes:

- At least one selected mission task.
- An available communication connection.
- Appropriate test-mode validation based on the active configuration.

Recorded-data test mode is used during the current testing workflow, depending on the active configuration.

The Assign Mission button is disabled when no tasks are selected or while the application is waiting for a mission acknowledgment.

### Mission Acknowledgment

After a mission request is submitted, the application uses mission acknowledgments to receive information about whether the request was accepted.

An acknowledgment confirms the response to the mission request. It does not independently confirm that the rover has started moving or completed the mission.

This distinction helps separate mission submission from actual rover execution.

## 7. Desktop and VR Interface Integration

The Rover UI supports both desktop and VR interfaces within the Unity project.

The two interfaces share mission-planning functionality and display related rover information.

The integration uses two main scripts:

- `RoverStatusUI.cs` updates rover information across the desktop and VR displays.
- `MissionPlanningUI.cs` synchronizes mission task selections between desktop and VR controls.

Both interfaces provide access to mission-planning controls and the Assign Mission function.

This shared behavior helps maintain consistent mission selections regardless of which interface the user is interacting with.

For additional information about headset configuration, XR interaction, and VR-specific functionality, refer to the Unity VR Development documentation.

## 8. User Feedback and Interface Behavior

The Rover UI provides feedback to help users understand the current application state.

Examples include:

| Interface condition | Display behavior |
| --- | --- |
| Initial application state | Rover status displays Standby |
| No selected tasks | Assigned Tasks displays No tasks selected |
| Mission started | Mission progress displays In Progress |
| Mission paused | Mission progress displays Paused |
| Mission reset | Mission progress displays Not Started |
| Waiting for acknowledgment | Assign Mission button is disabled |

These interface states help communicate mission-planning activity and prevent users from repeatedly submitting requests while an acknowledgment is pending.

## 9. Testing and Validation

The Rover UI should be tested to verify that its controls, displays, and mission-planning functionality behave as expected.

Important validation areas include:

| Test area | Validation objective |
| --- | --- |
| Initial state | Confirm the rover begins in Standby |
| Status display | Confirm rover status and telemetry fields are displayed |
| Mission controls | Verify Start, Pause, and Reset behavior |
| Task selection | Confirm all four mission tasks can be selected |
| Assigned Tasks | Verify selected tasks appear correctly |
| Route Overview | Confirm destinations correspond to selected tasks |
| Mission submission | Verify connection and test-mode validation |
| Mission acknowledgment | Confirm the application handles acknowledgment responses |
| Interface synchronization | Verify desktop and VR task selections remain consistent |

Testing should distinguish between successful UI interactions, accepted mission requests, and actual rover movement. These are separate stages of the overall system.

## 10. Future Development

Potential improvements to the Rover UI include:

- Improving dashboard organization and visual readability.
- Adding clearer visual indicators for mission states.
- Enhancing route visualization and destination feedback.
- Improving mission acknowledgment and error messages.
- Completing live telemetry integration through UnityBridge.
- Improving synchronization between rover status and incoming telemetry.
- Expanding mission progress feedback using actual mission status updates.
- Improving consistency between desktop and VR interfaces.
- Adding additional mission-management functionality.
- Continuing integration and testing with the UnityBridge subsystem.

These improvements can help make the Rover UI more informative, accessible, and effective as the Lunar Rover Digital Twin project develops.