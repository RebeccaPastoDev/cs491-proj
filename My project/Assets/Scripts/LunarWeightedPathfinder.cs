using System;
using System.Collections.Generic;
using System.Threading;

// A* uses Nick's edge costs and an admissible grid-distance lower bound.
// The cheapest cost per grid step bounds the remaining cost without assuming flat terrain.
public static class LunarWeightedPathfinder
{
    public sealed class Route
    {
        public readonly List<LunarNode> nodes;
        public readonly double cost;
        public readonly double distanceMeters;
        public readonly double energyWh, weightedEnergyWh;
        public readonly double[] segmentEnergyWh;
        public Route(List<LunarNode> nodes, double cost, double distanceMeters, double energyWh = 0,
            double weightedEnergyWh = 0, double[] segmentEnergyWh = null)
        { this.nodes = nodes; this.cost = cost; this.distanceMeters = distanceMeters; this.energyWh = energyWh;
          this.weightedEnergyWh = weightedEnergyWh; this.segmentEnergyWh = segmentEnergyWh ?? Array.Empty<double>(); }
    }

    public static Route FindRoute(LunarNode start, LunarNode goal)
    {
        if (start == null || goal == null) throw new ArgumentNullException();
        var edges = new LunarPathfinder().FindEdges(start, goal, MinimumStepCost(start),
            (_, edge) => edge.cost, CancellationToken.None);
        if (edges == null) throw new InvalidOperationException("No terrain route satisfies the 15° slope limit.");
        var path = new List<LunarNode> { start };
        double distance = 0, cost = 0;
        foreach (var edge in edges)
        {
            path.Add(edge.destination);
            distance += edge.horizontalDistance;
            cost += edge.cost;
        }
        return new Route(path, cost, distance);
    }

    // Compute one lower bound per obstacle-filtered graph, then reuse it for every leg.
    public static double MinimumEnergyStep(LunarNode[] graph, CancellationToken cancellation)
    {
        double minimum = double.PositiveInfinity;
        foreach (var node in graph)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!node.sampled) continue;
            foreach (var edge in node.edges)
            {
                if (!edge.traversable || edge.destination == null || !edge.destination.sampled) continue;
                int steps = LunarPathfinder.GridSteps(node, edge.destination);
                if (steps > 0) minimum = Math.Min(minimum, WeightedEnergy(node, edge) / steps);
            }
        }
        return double.IsInfinity(minimum) ? 0 : minimum;
    }

    public static Route FindEnergyRoute(LunarNode start, LunarNode goal, double minimumStep,
        double batteryWh, CancellationToken cancellation)
    {
        var edges = new LunarPathfinder().FindEdges(start, goal, minimumStep, WeightedEnergy, cancellation);
        if (edges == null) throw new InvalidOperationException("No route connects the selected stops on traversable terrain.");

        var nodes = new List<LunarNode>(edges.Count + 1) { start };
        var segments = new double[edges.Count];
        double cost = 0, distance = 0, energy = 0, weighted = 0;
        for (int i = 0; i < edges.Count; i++)
        {
            var edge = edges[i];
            double segment = SegmentEnergy(nodes[i], edge);
            segments[i] = segment;
            cost += edge.cost;
            distance += edge.horizontalDistance;
            energy += segment;
            weighted += segment * edge.cost / edge.horizontalDistance;
            nodes.Add(edge.destination);
        }
        if (energy > batteryWh)
            throw new InvalidOperationException($"Route needs {energy:F2} Wh with {batteryWh:F2} Wh available.");
        return new Route(nodes, cost, distance, energy, weighted, segments);
    }

    static double WeightedEnergy(LunarNode node, LunarEdge edge) =>
        SegmentEnergy(node, edge) * edge.cost / edge.horizontalDistance;

    // Match StreamingAssets/AStarPlanner/battery.py at the simulated 0.5 m/s.
    static double SegmentEnergy(LunarNode node, LunarEdge edge)
    {
        double rise = edge.destination.position.z - node.position.z;
        double horizontal = edge.horizontalDistance;
        if (!(horizontal > 0) || double.IsInfinity(horizontal) || edge.cost < horizontal ||
            !(Math.Abs(edge.slopeDegrees) <= 15) || double.IsNaN(edge.cost) || double.IsInfinity(edge.cost))
            throw new InvalidOperationException("Graph contains an invalid traversable edge.");
        double distance = Math.Sqrt(horizontal * horizontal + rise * rise);
        double driving = distance * 0.05 * (1 + Math.Max(edge.slopeDegrees, 0) / 10);
        return driving + 5 * (distance / 0.5 / 3600);
    }

    static double MinimumStepCost(LunarNode start)
    {
        double minimum = double.PositiveInfinity;
        var visited = new HashSet<LunarNode> { start };
        var pending = new Queue<LunarNode>();
        pending.Enqueue(start);
        while (pending.Count > 0)
        {
            var node = pending.Dequeue();
            foreach (var edge in node.edges)
            {
                if (!edge.traversable || edge.destination == null) continue;
                if (double.IsNaN(edge.cost) || double.IsInfinity(edge.cost) || edge.cost < 0)
                    throw new InvalidOperationException("Graph contains an invalid edge cost.");
                int steps = LunarPathfinder.GridSteps(node, edge.destination);
                if (steps > 0) minimum = Math.Min(minimum, edge.cost / steps);
                if (visited.Add(edge.destination)) pending.Enqueue(edge.destination);
            }
        }
        return double.IsInfinity(minimum) ? 0 : minimum;
    }

}
