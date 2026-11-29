# A* Pathfinding Algorithm

## Overview

The A* (A-Star) Pathfinding Algorithm helps the lunar rover identify an efficient route between a starting position and a destination.

For this project, A* was adapted for lunar navigation by considering terrain elevation, slopes, obstacles, travel distance, and estimated energy consumption. These factors are important because the lunar surface contains uneven terrain that can affect rover movement and navigation.

The pathfinding system is integrated into the Unity environment and works as part of the larger rover software system, connecting the digital lunar environment with the rover navigation functionality.

## How A* Works

A* is a search algorithm that evaluates possible routes using two main values:

- **Movement Cost (g):** Represents the accumulated cost of traveling from the starting point to the current node.
- **Heuristic Cost (h):** Estimates the remaining cost of traveling from the current node to the destination.

The algorithm combines these values to determine which nodes should be explored:

**f(n) = g(n) + h(n)**

The pathfinding process includes:

- **Starting Point:** Identifies the rover's starting or current position.
- **Destination:** Defines the target location.
- **Terrain Analysis:** Uses terrain information to evaluate elevation changes and possible obstacles.
- **Path Search:** Compares possible routes using movement costs and estimated remaining distance.
- **Route Selection:** Identifies a suitable path between the starting point and destination.

By evaluating possible routes, A* helps the rover navigate through the lunar environment while considering terrain conditions and movement costs.

## Terrain Data Acquisition

Cesium for Unity is used as the source of lunar terrain data within the Unity environment.

The terrain sampling process includes:

- Collecting latitude, longitude, and elevation information.
- Selecting a sampling location near the lunar south pole (approximately 88°S).
- Using terrain data with approximately 5-meter-per-pixel resolution.
- Sampling neighboring grid locations to build terrain information.

This terrain information provides the foundation for evaluating possible rover routes and creating a representation of the surrounding lunar surface.

## Graph Generation

The sampled terrain is converted into a graph containing nodes and edges. This graph provides the structure used by the A* algorithm to search for possible routes.

- **Nodes:** Represent individual terrain grid positions.
- **Edges:** Represent possible movements between neighboring nodes.
- **8-Connected Grid:** Allows movement in eight directions, including horizontal, vertical, and diagonal directions.
- **Edge Costs:** Consider distance, slope, traversability, and estimated energy consumption.
- **Blocked Paths:** Represent unsafe or blocked movements that are excluded from the graph.

The graph-generation process allows the algorithm to evaluate different movement possibilities and identify suitable routes across the lunar terrain.

## A* Pathfinding Implementation

The A* algorithm uses the generated terrain graph to search for a route between the starting position and destination.

During the search, the algorithm evaluates neighboring nodes and compares their movement costs and estimated remaining costs.

The algorithm uses the following relationship:

**f(n) = g(n) + h(n)**

Where:

- **g(n):** Represents the accumulated cost of reaching a node.
- **h(n):** Estimates the remaining cost to reach the destination.
- **f(n):** Represents the total estimated cost used to prioritize nodes during the search.

By evaluating these costs, A* identifies a suitable route through the terrain graph.

The pathfinding implementation is integrated with the Unity lunar environment, allowing routes to be calculated within the digital lunar environment.

## Terrain Costs and Energy Considerations

The pathfinding system considers several factors when evaluating possible routes:

- **Distance:** Measures the distance between neighboring nodes.
- **Slope:** Considers changes in terrain elevation.
- **Obstacles:** Identifies movements or terrain areas that may be unsuitable for rover travel.
- **Energy Consumption:** Estimates the energy required to travel along a route.

These factors help the algorithm evaluate possible routes while balancing travel efficiency, terrain conditions, and estimated energy requirements.

## Unity Integration

The A* pathfinding system is integrated into the Unity lunar environment.

Unity provides the virtual environment where the rover operates, while Cesium for Unity supplies the lunar terrain information used by the navigation system.

The integration connects the terrain representation and pathfinding functionality, allowing routes to be calculated within the digital lunar environment.

This integration is part of the larger software system that connects the rover's navigation, simulation, and control components.

## Integration with the Rover System

The pathfinding system is part of the project's broader software architecture, which brings together:

- **A* Pathfinding:** Calculates suitable routes across the lunar terrain.
- **Unity:** Provides the lunar digital twin and simulation environment.
- **VR:** Supports interaction with the virtual rover environment.
- **Qt:** Provides the rover control interface and software communication components.
- **Physical Rover:** Connects the software system to the physical rover platform.

These components work together to connect virtual simulation, navigation, control, and physical rover functionality.

## Handoff Notes for the Next Team

The A* pathfinding system has been implemented and integrated with the Unity lunar environment. The next team should use the existing implementation as the starting point for future development rather than rebuilding the pathfinding system from the beginning.

The existing system includes:

- A* pathfinding for route calculation.
- Cesium terrain data and terrain sampling.
- An 8-connected terrain graph.
- Movement costs that account for distance, slope, traversability, and estimated energy consumption.
- Integration with the Unity lunar environment.

### Recommended Areas for Future Development

The next team can continue improving the project by focusing on:

- Reviewing the existing A* implementation and understanding how terrain nodes and movement costs are calculated.
- Improving terrain analysis and obstacle detection.
- Refining energy consumption calculations.
- Expanding route planning for additional destinations and rover missions.
- Improving navigation performance across more complex lunar terrain.
- Maintaining and expanding the integration between Unity, VR, Qt, and the physical rover.

### Recommendations Before Making Changes

Before modifying the existing system, the next team should review the current source code, Unity scene, project documentation, and integration setup.

This will help them understand how the components work together, avoid duplicating completed work, and identify opportunities for improvement.

## Project Goal

The goal of the A* pathfinding system is to provide the lunar rover with a reliable navigation solution that can identify suitable routes across the lunar surface while considering terrain conditions, obstacles, travel distance, and estimated energy consumption.

By integrating A* with Unity, VR, Qt, and the physical rover, the project brings together route planning, the lunar digital twin, and rover navigation to support lunar exploration.