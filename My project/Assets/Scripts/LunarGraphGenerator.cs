using System;
using CesiumForUnity;
using Unity.Mathematics;
using UnityEngine;

public class LunarGraphGenerator
{
    const double MoonRadiusMeters = 1737400;
    const double MaximumSlopeDegrees = 5;
    const double SlopePenaltyWeight = 0.5;
    const float ClearanceRadius = 3f;
    const double RadiansPerDegree = Math.PI / 180;

    public LunarNode[] GenerateGraph(double3[] grid, int gridDimension, CesiumGeoreference moonGeoreference,
        LayerMask navigationObstacleMask)
    {
        if (grid == null || gridDimension < 1 || grid.Length != (long)gridDimension * gridDimension)
            throw new ArgumentException("Grid dimensions must match the sampled terrain.", nameof(grid));
        if (moonGeoreference == null) throw new ArgumentNullException(nameof(moonGeoreference));

        var nodes = new LunarNode[grid.Length];
        var clearancePoints = new Vector3[grid.Length];
        for (int index = 0; index < grid.Length; index++)
        {
            var position = grid[index];
            if (!math.all(math.isfinite(position)))
                throw new ArgumentException("The terrain grid contains an invalid height sample.", nameof(grid));
            var node = new LunarNode { row = index / gridDimension, col = index % gridDimension, position = position };
            nodes[index] = node;
            var fixedPosition = moonGeoreference.ellipsoid.LongitudeLatitudeHeightToCenteredFixed(position);
            var local = moonGeoreference.TransformEarthCenteredEarthFixedPositionToUnity(fixedPosition);
            clearancePoints[index] = moonGeoreference.transform.TransformPoint(
                new Vector3((float)local.x, (float)local.y, (float)local.z)) + Vector3.up;
        }

        Physics.SyncTransforms();
        for (int index = 0; index < nodes.Length; index++)
        {
            var current = nodes[index];
            for (int rowOffset = -1; rowOffset <= 1; rowOffset++)
            for (int colOffset = -1; colOffset <= 1; colOffset++)
            {
                if (rowOffset == 0 && colOffset == 0) continue;
                int row = current.row + rowOffset;
                int col = current.col + colOffset;
                if ((uint)row >= (uint)gridDimension || (uint)col >= (uint)gridDimension) continue;

                int nextIndex = row * gridDimension + col;
                var neighbor = nodes[nextIndex];
                double distance = HorizontalDistance(current.position, neighbor.position);
                double slope = Math.Atan2(neighbor.position.z - current.position.z, distance) / RadiansPerDegree;
                double absoluteSlope = Math.Abs(slope);
                bool traversable = distance > 0 && absoluteSlope <= MaximumSlopeDegrees &&
                    !Physics.CheckCapsule(clearancePoints[index], clearancePoints[nextIndex], ClearanceRadius,
                        navigationObstacleMask, QueryTriggerInteraction.Ignore);
                current.edges.Add(new LunarEdge
                {
                    destination = neighbor,
                    horizontalDistance = distance,
                    slopeDegrees = slope,
                    cost = distance * (1 + SlopePenaltyWeight * absoluteSlope / MaximumSlopeDegrees),
                    traversable = traversable
                });
            }
        }
        return nodes;
    }

    static double HorizontalDistance(double3 first, double3 second)
    {
        double radius = MoonRadiusMeters + (first.z + second.z) / 2;
        double averageLatitude = (first.y + second.y) * RadiansPerDegree / 2;
        double northSouth = radius * (second.y - first.y) * RadiansPerDegree;
        double eastWest = radius * Math.Cos(averageLatitude) * (second.x - first.x) * RadiansPerDegree;
        return Math.Sqrt(northSouth * northSouth + eastWest * eastWest);
    }
}
