using System;
using System.Collections.Generic;

public class LunarPathfinder
{
    public List<LunarNode> FindPath(LunarNode start, LunarNode goal, double minTraversableEdgeCost)
    {
        if (start == null) throw new ArgumentNullException(nameof(start));
        if (goal == null) throw new ArgumentNullException(nameof(goal));
        if (double.IsInfinity(minTraversableEdgeCost)) minTraversableEdgeCost = 0;

        double Estimate(LunarNode node) => minTraversableEdgeCost *
            Math.Max(Math.Abs(node.row - goal.row), Math.Abs(node.col - goal.col));

        var best = new Dictionary<LunarNode, double> { [start] = 0 };
        var previous = new Dictionary<LunarNode, LunarNode>();
        long order = 0;
        var frontier = new SortedSet<(double priority, long order, double cost, LunarNode node)>(
            Comparer<(double priority, long order, double cost, LunarNode node)>.Create((a, b) =>
            {
                int priorityOrder = a.priority.CompareTo(b.priority);
                return priorityOrder != 0 ? priorityOrder : a.order.CompareTo(b.order);
            }));
        frontier.Add((Estimate(start), order++, 0, start));

        while (frontier.Count > 0)
        {
            var current = frontier.Min;
            frontier.Remove(current);
            if (current.cost > best[current.node]) continue;
            if (current.node == goal)
            {
                var path = new List<LunarNode> { goal };
                while (previous.TryGetValue(path[path.Count - 1], out var parent)) path.Add(parent);
                path.Reverse();
                return path;
            }

            foreach (var edge in current.node.edges)
            {
                if (!edge.traversable) continue;
                var next = edge.destination;
                double cost = current.cost + edge.cost;
                if (best.TryGetValue(next, out double existing) && cost >= existing) continue;
                best[next] = cost;
                previous[next] = current.node;
                frontier.Add((cost + Estimate(next), order++, cost, next));
            }
        }

        return new List<LunarNode>();
    }
}
