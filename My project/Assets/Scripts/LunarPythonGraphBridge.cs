using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

// Supplies Nick's sampled graph to the user's original Python A* and battery model.
public static class LunarPythonGraphBridge
{
    [Serializable] public class Cell { public int row, column; }
    [Serializable] public class Edge { public int source, target; public double cost, distance, slope; }
    [Serializable] public class Request
    {
        public int rows, columns;
        public double[] heights;
        public bool[] walkable;
        public Cell start, goal;
        public double battery = 100, spacing = 5, speed = 0.5, maxSlope = 15;
        public List<Edge> edges = new List<Edge>();
    }
    [Serializable] class Response
    {
        public bool feasible;
        public string reason, error;
        public double energyWh, weightedEnergyWh, nickCost;
        public Cell[] waypoints;
        public double[] segmentEnergyWh;
    }

    public static async Task<LunarWeightedPathfinder.Route> FindRouteAsync(LunarNode[] graph, int dimension,
        LunarNode start, LunarNode goal, CancellationToken cancellation, double batteryWh = 100)
    {
        var request = new Request {
            rows = dimension, columns = dimension, heights = new double[graph.Length], walkable = new bool[graph.Length],
            start = new Cell { row = start.row, column = start.col }, goal = new Cell { row = goal.row, column = goal.col }, battery = batteryWh
        };
        foreach (var node in graph)
        {
            int index = node.row * dimension + node.col;
            request.walkable[index] = node.sampled;
            request.heights[index] = node.sampled ? node.position.z : 0; // The walkable mask excludes missing heights.
            foreach (var edge in node.edges)
                if (edge.traversable && edge.destination.sampled)
                    request.edges.Add(new Edge { source = index, target = edge.destination.row * dimension + edge.destination.col,
                        cost = edge.cost, distance = edge.horizontalDistance, slope = edge.slopeDegrees });
        }
        string json = JsonUtility.ToJson(request);
        string script = Path.Combine(Application.streamingAssetsPath, "AStarPlanner", "route_request.py");
        string diagnosticDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library"));
        File.WriteAllText(Path.Combine(diagnosticDirectory, "CombinedAStarRequest.json"), json);
        string result = await Task.Run(() =>
        {
            cancellation.ThrowIfCancellationRequested();
            var info = new ProcessStartInfo {
                FileName = "/usr/bin/python3", Arguments = "\"" + script + "\"",
                UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
                RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(script)
            };
            using (var process = Process.Start(info))
            {
                if (process == null) throw new InvalidOperationException("Could not start the Python A* planner.");
                using (cancellation.Register(() => { try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { } }))
                {
                    var output = process.StandardOutput.ReadToEndAsync();
                    var error = process.StandardError.ReadToEndAsync();
                    process.StandardInput.Write(json); process.StandardInput.Close();
                    if (!process.WaitForExit(20000)) { process.Kill(); throw new TimeoutException("Python A* exceeded 20 seconds."); }
                    cancellation.ThrowIfCancellationRequested();
                    if (process.ExitCode != 0) throw new InvalidOperationException("Python A* failed: " + error.GetAwaiter().GetResult());
                    return output.GetAwaiter().GetResult();
                }
            }
        }, cancellation);
        cancellation.ThrowIfCancellationRequested();
        File.WriteAllText(Path.Combine(diagnosticDirectory, "CombinedAStarResponse.json"), result);
        var response = JsonUtility.FromJson<Response>(result);
        if (response == null || !response.feasible)
            throw new InvalidOperationException("Python A*: " + (response?.error ?? response?.reason ?? "Invalid response"));
        if (response.waypoints == null || response.waypoints.Length == 0 || response.segmentEnergyWh == null ||
            response.segmentEnergyWh.Length != response.waypoints.Length - 1)
            throw new InvalidOperationException("Python A* returned an incomplete route.");
        var path = new List<LunarNode>();
        double cost = 0, distance = 0, energy = 0;
        foreach (var cell in response.waypoints)
        {
            if (cell.row < 0 || cell.row >= dimension || cell.column < 0 || cell.column >= dimension)
                throw new InvalidOperationException("Python route leaves the sampled graph.");
            var node = graph[cell.row * dimension + cell.column];
            if (!node.sampled) throw new InvalidOperationException("Python route crosses missing terrain.");
            if (path.Count > 0)
            {
                var edge = path[path.Count - 1].edges.Find(e => e.traversable && e.destination == node);
                if (edge == null) throw new InvalidOperationException("Python route crosses a blocked graph edge.");
                cost += edge.cost; distance += edge.horizontalDistance;
                var segment = response.segmentEnergyWh[path.Count - 1];
                if (double.IsNaN(segment) || double.IsInfinity(segment) || segment < 0) throw new InvalidOperationException("Invalid segment energy.");
                energy += segment;
            }
            path.Add(node);
        }
        if (path[0] != start || path[path.Count - 1] != goal || Math.Abs(energy - response.energyWh) > 0.001 ||
            Math.Abs(cost - response.nickCost) > 0.01 || energy > batteryWh)
            throw new InvalidOperationException("Python route totals or endpoints do not match the graph.");
        return new LunarWeightedPathfinder.Route(path, cost, distance, energy, response.weightedEnergyWh, response.segmentEnergyWh);
    }
}
