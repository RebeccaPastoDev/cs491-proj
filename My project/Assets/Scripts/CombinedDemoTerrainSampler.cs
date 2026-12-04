using System;
using System.Threading;
using System.Threading.Tasks;
using CesiumForUnity;
using Unity.Mathematics;
using UnityEngine;

public class CombinedDemoTerrainSampler : MonoBehaviour
{
    public Cesium3DTileset moonTiles;
    public bool[] SampledVertices { get; private set; }

    // Coordinates and heights remain in Nick's longitude / latitude / metres format.
    public async Task<double3[]> SampleGridAsync(double3 center, int dimension,
        double spacingMeters, CancellationToken cancellation = default)
    {
        if (moonTiles == null) throw new InvalidOperationException("Assign the Cesium Moon tileset.");
        if (dimension < 3 || dimension > 201 || dimension % 2 == 0)
            throw new ArgumentOutOfRangeException(nameof(dimension));
        if (!math.all(math.isfinite(center)) || spacingMeters <= 0 || (double.IsNaN(spacingMeters) || double.IsInfinity(spacingMeters)))
            throw new ArgumentException("Invalid terrain grid settings.");
        var centerResult = await SampleAsync(new[] { center }, cancellation);
        if (!math.all(math.isfinite(centerResult[0]))) throw new InvalidOperationException("Cesium cannot sample the rover location. Check the Moon terrain connection.");
        double radius = 1737400.0 + centerResult[0].z;
        double cosine = Math.Cos(center.y * Math.PI / 180.0);
        if (radius <= 0 || Math.Abs(cosine) < 0.0001)
            throw new InvalidOperationException("Terrain grid is too close to the lunar pole.");
        double latitudeStep = spacingMeters / radius * 180.0 / Math.PI;
        double longitudeStep = latitudeStep / cosine;
        var grid = new double3[dimension * dimension];
        for (int row = 0; row < dimension; row++)
            for (int col = 0; col < dimension; col++)
                grid[row * dimension + col] = new double3(
                    center.x - (col - dimension / 2) * longitudeStep,
                    center.y - (row - dimension / 2) * latitudeStep, 0);
        for (int start = 0; start < grid.Length; start += 256)
        {
            cancellation.ThrowIfCancellationRequested();
            int count = Math.Min(256, grid.Length - start);
            var batch = new double3[count];
            Array.Copy(grid, start, batch, 0, count);
            var sampled = await SampleAsync(batch, cancellation);
            Array.Copy(sampled, 0, grid, start, count);
        }
        SampledVertices = new bool[grid.Length];
        int missing = 0;
        for (int i = 0; i < grid.Length; i++) { SampledVertices[i] = math.all(math.isfinite(grid[i])); if (!SampledVertices[i]) missing++; }
        if (missing > 0) Debug.LogWarning($"Lunar grid: {missing}/{grid.Length} missing height samples blocked.", this);
        return grid;
    }

    public async Task<double3[]> SampleAsync(double3[] positions, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var output = new double3[positions.Length];
        var unresolved = new int[positions.Length];
        for (int i = 0; i < output.Length; i++)
        {
            output[i] = new double3(positions[i].xy, double.NaN);
            unresolved[i] = i;
        }

        int count = unresolved.Length;
        for (int attempt = 0; attempt < 3 && count > 0; attempt++)
        {
            if (attempt > 0) await Task.Delay(250, cancellation);
            var batch = positions;
            if (attempt > 0)
            {
                batch = new double3[count];
                for (int i = 0; i < count; i++) batch[i] = positions[unresolved[i]];
            }

            var request = moonTiles.SampleHeightMostDetailed(batch);
            using var watchdog = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            var timeout = Task.Delay(TimeSpan.FromSeconds(45), watchdog.Token);
            if (await Task.WhenAny(request, timeout) != request)
            {
                cancellation.ThrowIfCancellationRequested();
                throw new TimeoutException("Cesium terrain sampling timed out. Check the terrain connection.");
            }
            watchdog.Cancel();
            var result = await request;
            cancellation.ThrowIfCancellationRequested();

            int missing = 0;
            for (int i = 0; i < count; i++)
            {
                int index = unresolved[i];
                var sample = result.longitudeLatitudeHeightPositions[i];
                if (result.sampleSuccess[i] && math.all(math.isfinite(sample)))
                    output[index] = sample;
                else
                    unresolved[missing++] = index;
            }
            count = missing;
        }
        return output;
    }

    [ContextMenu("Sample Moon Terrain")]
    async void SampleMoonTerrain()
    {
        try
        {
            var grid = await SampleGridAsync(new double3(0, -88, 0), 101, 5);
            var graph = new CombinedDemoGraphGenerator().GenerateGraph(grid, 101, SampledVertices);
            Debug.Log($"Lunar graph: {graph.Length} sampled nodes.", this);
        }
        catch (Exception error) { Debug.LogWarning(error.Message, this); }
    }
}
