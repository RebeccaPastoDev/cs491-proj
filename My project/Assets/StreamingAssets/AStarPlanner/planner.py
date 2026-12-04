import heapq
import math

from battery import energy_cost


def plan(
    grid,
    start,
    goal,
    battery,
    spacing=1.0,
    speed=0.5,
    max_slope=20.0,
    graph_edges=None,
):
    """Find a route using A*: original energy costs, or Nick-weighted energy with graph_edges.

    grid: rows of elevations in meters; None marks an obstacle
    start, goal: (row, column) tuples
    battery: available energy in Wh
    spacing: horizontal distance between adjacent cells in meters
    speed: rover speed in meters per second
    max_slope: maximum absolute slope in degrees, uphill or downhill

    The default slope limit is a placeholder simulation setting.
    Returns waypoints, energy_wh, feasible, and reason.
    """
    if not grid or not grid[0]:
        raise ValueError("Grid cannot be empty.")

    rows = len(grid)
    columns = len(grid[0])

    if any(len(row) != columns for row in grid):
        raise ValueError("Grid must be rectangular.")

    if not math.isfinite(battery) or battery < 0:
        raise ValueError("Battery must be finite and nonnegative.")

    if not math.isfinite(spacing) or spacing <= 0:
        raise ValueError("Spacing must be finite and positive.")

    if not math.isfinite(speed) or speed <= 0:
        raise ValueError("Speed must be finite and positive.")

    if not math.isfinite(max_slope) or not 0 <= max_slope < 90:
        raise ValueError(
            "Maximum slope must be at least 0 and less than 90 degrees."
        )

    for row in grid:
        for elevation in row:
            if elevation is not None and not math.isfinite(elevation):
                raise ValueError("Elevations must be finite or None.")

    for point in (start, goal):
        if (
            not isinstance(point, (tuple, list))
            or len(point) != 2
            or any(
                not isinstance(value, int) or isinstance(value, bool)
                for value in point
            )
        ):
            raise ValueError(
                "Start and goal must each contain two integer coordinates."
            )

        row, column = point

        if not (0 <= row < rows and 0 <= column < columns):
            raise ValueError("Start and goal must be inside the grid.")

        if grid[row][column] is None:
            raise ValueError("Start and goal cannot be obstacles.")

    start = tuple(start)
    goal = tuple(goal)

    minimum_graph_step = 0.0
    if graph_edges is not None:
        ratios = []
        for origin, edges in graph_edges.items():
            for target, cost, horizontal, slope in edges:
                if cost < horizontal or horizontal <= 0 or not all(math.isfinite(v) for v in (cost, horizontal, slope)):
                    raise ValueError("Invalid graph edge weights.")
                steps = max(abs(origin[0] - target[0]), abs(origin[1] - target[1]))
                if steps:
                    rise = grid[target[0]][target[1]] - grid[origin[0]][origin[1]]
                    weighted_energy = energy_cost(slope, speed, math.hypot(horizontal, rise)) * cost / horizontal
                    ratios.append(weighted_energy / steps)
        minimum_graph_step = min(ratios, default=0.0)

    def heuristic(point):
        if graph_edges is not None:
            return max(abs(point[0] - goal[0]), abs(point[1] - goal[1])) * minimum_graph_step
        # With four-direction movement, Manhattan distance is a lower
        # bound on horizontal travel. Flat travel provides the minimum
        # energy per meter under the current battery model.
        steps = abs(point[0] - goal[0]) + abs(point[1] - goal[1])
        return energy_cost(0, speed, steps * spacing)

    frontier = [(heuristic(start), 0.0, start)]
    best_energy = {start: 0.0}
    came_from = {}
    segment_energy = {}
    nick_cost = {}

    while frontier:
        _, current_energy, current = heapq.heappop(frontier)

        if current_energy > best_energy[current]:
            continue

        if current == goal:
            path = [current]

            while current in came_from:
                current = came_from[current]
                path.append(current)

            path.reverse()
            physical_energy = sum(segment_energy[node] for node in path[1:])
            nick_total = sum(nick_cost[node] for node in path[1:])
            if physical_energy > battery:
                return {"waypoints": [], "energy_wh": physical_energy, "feasible": False,
                        "reason": "insufficient_battery", "weighted_energy_wh": current_energy}
            return {
                "waypoints": path,
                "energy_wh": physical_energy,
                "weighted_energy_wh": current_energy,
                "nick_cost": nick_total,
                "feasible": True,
                "reason": "ok",
            }

        row, column = current

        # The original four-neighbor grid remains the default. Unity can supply Nick's directed graph.
        if graph_edges is None:
            neighbors = [((row + dr, column + dc), spacing, spacing, None)
                         for dr, dc in ((-1, 0), (1, 0), (0, -1), (0, 1))]
        else:
            neighbors = graph_edges.get(current, ())
        for neighbor, edge_weight, horizontal, graph_slope in neighbors:
            next_row, next_column = neighbor

            if not (0 <= next_row < rows and 0 <= next_column < columns):
                continue

            next_elevation = grid[next_row][next_column]

            if next_elevation is None:
                continue

            elevation_change = next_elevation - grid[row][column]
            slope = math.degrees(
                math.atan2(elevation_change, horizontal)
            )

            if graph_slope is not None:
                slope = graph_slope

            # Reject steep uphill and downhill segments.
            if abs(slope) > max_slope:
                continue

            distance = math.hypot(horizontal, elevation_change)
            step_energy = energy_cost(slope, speed, distance)
            penalty = edge_weight / horizontal if graph_edges is not None else 1.0
            new_energy = current_energy + step_energy * penalty
            neighbor = (next_row, next_column)

            if new_energy < best_energy.get(neighbor, math.inf):
                best_energy[neighbor] = new_energy
                came_from[neighbor] = current
                segment_energy[neighbor] = step_energy
                nick_cost[neighbor] = edge_weight if graph_edges is not None else 0.0

                heapq.heappush(
                    frontier,
                    (
                        new_energy + heuristic(neighbor),
                        new_energy,
                        neighbor,
                    ),
                )

    return {
        "waypoints": [],
        "energy_wh": None,
        "feasible": False,
        "reason": "no_path",
    }