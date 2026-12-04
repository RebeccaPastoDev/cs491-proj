using System;
using System.Collections.Generic;
using System.Threading;

// Nick's Unity A* uses a Chebyshev lower bound for the eight-connected lunar graph.
public class LunarPathfinder
{
    public List<LunarNode> FindPath(LunarNode start, LunarNode goal, double minTraversableEdgeCost)
    {
        var path = FindEdges(start, goal, minTraversableEdgeCost, (_, edge) => edge.cost, CancellationToken.None);
        var nodes = new List<LunarNode>();
        if (path == null) return nodes;
        nodes.Add(start);
        foreach (var edge in path) nodes.Add(edge.destination);
        return nodes;
    }

    internal List<LunarEdge> FindEdges(LunarNode start, LunarNode goal, double minimumStepCost,
        Func<LunarNode, LunarEdge, double> edgeCost, CancellationToken cancellation)
    {
        if (start == null) throw new ArgumentNullException(nameof(start));
        if (goal == null) throw new ArgumentNullException(nameof(goal));
        cancellation.ThrowIfCancellationRequested();
        if (!start.sampled || !goal.sampled) return null;

        if (double.IsInfinity(minimumStepCost)) minimumStepCost = 0;
        double Heuristic(LunarNode node) => minimumStepCost * GridSteps(node, goal);
        var scores = new Dictionary<LunarNode, double> { [start] = 0 };
        var previous = new Dictionary<LunarNode, (LunarNode node, LunarEdge edge)>();
        long sequence = 0;
        var frontier = new SortedSet<(double priority, long order, double cost, LunarNode node)>(
            Comparer<(double priority, long order, double cost, LunarNode node)>.Create((first, second) =>
            {
                int priorityOrder = first.priority.CompareTo(second.priority);
                return priorityOrder != 0 ? priorityOrder : first.order.CompareTo(second.order);
            }));
        frontier.Add((Heuristic(start), sequence++, 0, start));
        while (frontier.Count > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            var current = frontier.Min;
            frontier.Remove(current);
            if (current.cost > scores[current.node]) continue;
            if (current.node == goal)
            {
                var path = new List<LunarEdge>();
                for (var node = goal; node != start;)
                {
                    var link = previous[node];
                    path.Add(link.edge);
                    node = link.node;
                }
                path.Reverse();
                return path;
            }

            foreach (var edge in current.node.edges)
            {
                if (!edge.traversable || edge.destination == null || !edge.destination.sampled) continue;
                double stepCost = edgeCost(current.node, edge);
                if (double.IsNaN(stepCost) || double.IsInfinity(stepCost) || stepCost < 0)
                    throw new InvalidOperationException("Graph contains an invalid edge cost.");
                var next = edge.destination;
                double tentative = current.cost + stepCost;
                if (scores.TryGetValue(next, out double known) && tentative >= known) continue;
                scores[next] = tentative;
                previous[next] = (current.node, edge);
                frontier.Add((tentative + Heuristic(next), sequence++, tentative, next));
            }
        }
        return null;
    }

    internal static int GridSteps(LunarNode first, LunarNode second) =>
        Math.Max(Math.Abs(first.row - second.row), Math.Abs(first.col - second.col));
}
