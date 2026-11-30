using System.Runtime.CompilerServices;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlipsAndBlops.Sampling;

/// <summary>A point of a Poisson-disk sample and the radius of its disk.</summary>
/// <param name="Position">Where the point lies.</param>
/// <param name="Radius">The radius of the point's disk: no other disk overlaps it.</param>
public readonly record struct PoissonDisk(Vector2 Position, float Radius);

/// <summary>
/// Blue noise with a radius that can change from place to place: Bridson's Poisson-disk sampling, where every point
/// carries a disk and no two disks overlap. Points spread evenly but never on a grid, and a region asking for small
/// radii fills with more, smaller disks. It runs in time linear in the number of points.
/// </summary>
public static class PoissonDiskSampler
{
    /// <summary>
    /// Fills the rectangle from <paramref name="min"/> to <paramref name="max"/> with non-overlapping disks.
    /// </summary>
    /// <param name="min">The rectangle's lowest corner.</param>
    /// <param name="max">The rectangle's highest corner.</param>
    /// <param name="minRadius">The smallest radius <paramref name="radiusAt"/> returns.</param>
    /// <param name="maxRadius">The largest radius <paramref name="radiusAt"/> returns; it sets the grid's cell.</param>
    /// <param name="radiusAt">The radius of a disk centred at a point; clamped to the two bounds above.</param>
    /// <param name="accept">Whether a point may hold a disk, such as one inside an area; every point is accepted when <c>null</c>.</param>
    /// <param name="random">The source of randomness; the same seed gives the same disks.</param>
    /// <param name="attempts">How many candidates are tried around each disk before it is given up on.</param>
    /// <param name="seedAttempts">
    /// How many places are tried in each coarse cell for a disk to start growing from, until one is accepted. One is
    /// enough where most of the rectangle is accepted; a narrow accepted region, such as a strip along a road, needs
    /// more, or most of its cells never start.
    /// </param>
    /// <returns>The disks, in the order they were placed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static IReadOnlyList<PoissonDisk> Sample(
        Vector2 min,
        Vector2 max,
        float minRadius,
        float maxRadius,
        Func<Vector2, float> radiusAt,
        Func<Vector2, bool>? accept,
        Random random,
        int attempts = 30,
        int seedAttempts = 1)
    {
        ArgumentNullException.ThrowIfNull(radiusAt);
        ArgumentNullException.ThrowIfNull(random);
        if (minRadius <= 0)
            throw new ArgumentOutOfRangeException(nameof(minRadius), minRadius, "The smallest radius must be above 0.");
        if (maxRadius < minRadius)
            throw new ArgumentOutOfRangeException(nameof(maxRadius), maxRadius, "The largest radius is below the smallest.");

        var disks = new List<PoissonDisk>();
        var size = max - min;
        if (size.X <= 0 || size.Y <= 0)
            return disks;

        // Cells as large as the largest disk, so a disk's neighbours are in the cells around its own, however much
        // the radius changes. A cell can hold several small disks: each cell starts a chain through `next`.
        var cell = maxRadius;
        var columns = Math.Max(1, (int)MathF.Ceiling(size.X / cell));
        var rows = Math.Max(1, (int)MathF.Ceiling(size.Y / cell));
        var grid = new int[columns * rows];
        Array.Fill(grid, -1);
        var next = new List<int>();
        var active = new List<int>();

        float RadiusAt(Vector2 point) => Math.Clamp(radiusAt(point), minRadius, maxRadius);

        (int Column, int Row) CellOf(Vector2 point) => (
            Math.Clamp((int)((point.X - min.X) / cell), 0, columns - 1),
            Math.Clamp((int)((point.Y - min.Y) / cell), 0, rows - 1));

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        bool Fits(Vector2 point, float radius)
        {
            if (point.X < min.X || point.Y < min.Y || point.X > max.X || point.Y > max.Y)
                return false;
            var reach = (int)MathF.Ceiling((radius + maxRadius) / cell);
            var (column, row) = CellOf(point);
            for (var y = Math.Max(0, row - reach); y <= Math.Min(rows - 1, row + reach); y++)
            {
                for (var x = Math.Max(0, column - reach); x <= Math.Min(columns - 1, column + reach); x++)
                {
                    for (var index = grid[y * columns + x]; index >= 0; index = next[index])
                    {
                        var other = disks[index];
                        var apart = radius + other.Radius;
                        if (Vector2.DistanceSquared(point, other.Position) < apart * apart)
                            return false;
                    }
                }
            }
            return accept is null || accept(point);
        }

        bool TryPlace(Vector2 point)
        {
            var radius = RadiusAt(point);
            if (!Fits(point, radius))
                return false;
            var (column, row) = CellOf(point);
            next.Add(grid[row * columns + column]);
            grid[row * columns + column] = disks.Count;
            active.Add(disks.Count);
            disks.Add(new PoissonDisk(point, radius));
            return true;
        }

        // One seed per coarse cell, so areas the accepted region splits apart (such as blocks between roads) each
        // start growing, instead of waiting for a candidate to jump the gap.
        var coarse = 4 * maxRadius;
        for (var y = min.Y; y < max.Y; y += coarse)
        {
            for (var x = min.X; x < max.X; x += coarse)
            {
                for (var attempt = 0; attempt < Math.Max(seedAttempts, 1); attempt++)
                {
                    var seed = new Vector2(
                        Math.Min(max.X, x + (float)random.NextDouble() * coarse),
                        Math.Min(max.Y, y + (float)random.NextDouble() * coarse));
                    if (TryPlace(seed))
                        break;
                }
            }
        }

        while (active.Count > 0)
        {
            var slot = random.Next(active.Count);
            var parent = disks[active[slot]];
            var placed = false;
            for (var attempt = 0; attempt < attempts && !placed; attempt++)
            {
                var angle = (float)(random.NextDouble() * Math.Tau);
                var distance = parent.Radius + minRadius + (float)random.NextDouble() * (parent.Radius + maxRadius);
                placed = TryPlace(parent.Position + distance * new Vector2(MathF.Cos(angle), MathF.Sin(angle)));
            }
            if (!placed)
            {
                active[slot] = active[^1];
                active.RemoveAt(active.Count - 1);
            }
        }

        return disks;
    }
}
