using System.Runtime.CompilerServices;
using System.Collections.Immutable;
using System.Numerics;
using BlipsAndBlops.Sampling;
using BlipsAndBlops.Geometry;
using InteractiveFiction.Roads.Models;

namespace InteractiveFiction.Buildings.Models;

/// <summary>
/// Fills the city limits with buildings that keep clear of the roads, in a few quick passes:
/// <list type="number">
/// <item><b>Districts.</b> A handful of seeded points, each with a lot size and a height. Every place takes after
/// the district nearest to it, so buildings of a kind cluster.</item>
/// <item><b>Lots.</b> Blue noise: Poisson disks whose radius comes from the district, spread over the city limits
/// away from the roads. No two lots overlap.</item>
/// <item><b>Fit.</b> A rectangle in every lot, turned to the nearest road, with a random aspect; shrunk where it
/// would come too close to a road or the limits.</item>
/// <item><b>Grow.</b> Every rectangle pushes its sides out into the space around it, until it meets a neighbour, a
/// road, the limits or its largest size, so the city closes up without every building looking alike.</item>
/// <item><b>Heights.</b> From the district, skewed so most buildings are low and the towers stand together.</item>
/// </list>
/// The same network, limits and settings always give the same city.
/// </summary>
public static class BuildingGenerator
{
    private const int ShrinkSteps = 6;

    // Fewer than Bridson's usual 30 tries: the grow pass fills what the lots leave open anyway.
    private const int SampleAttempts = 12;
    private const float ShrinkFactor = 0.8f;

    private sealed record District(Vector2 Position, float Size, float Height);

    /// <summary>The buildings of the city.</summary>
    /// <returns>The buildings; none when the limits enclose no area.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public static ImmutableList<Building> Generate(RoadNetwork network, CityLimits limits, BuildingSettings settings,
        ImmutableList<OrientedRectangle>? reservations = null)
    {
        if (!limits.IsClosedArea)
            return ImmutableList<Building>.Empty;

        var s = settings.Sanitized();
        var reserved = reservations ?? ImmutableList<OrientedRectangle>.Empty;
        var random = new Random(s.Seed);
        var roads = network.Roads
            .Select(road => (Flat(network.Node(road.A).Position), Flat(network.Node(road.B).Position)))
            .ToArray();
        var edges = limits.Edges.Select(edge => (edge.Start, edge.End)).ToArray();
        var outline = limits.Points.ToArray();
        var (min, max) = Bounds(limits);

        var districts = Districts(limits, min, max, s, random);
        var minRadius = s.MinLot * (1 - s.LotJitter);
        var maxRadius = s.MaxLot * (1 + s.LotJitter);

        float LotAt(Vector2 point) =>
            float.Lerp(s.MinLot, s.MaxLot, Nearest(districts, point).Size) * (1 + s.LotJitter * (2 * (float)random.NextDouble() - 1));

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        bool Open(Vector2 point) =>
            Inside(outline, point)
            && Beyond(edges, point, s.LimitMargin + s.MinSide / 2)
            && Beyond(roads, point, s.RoadMargin + s.MinSide / 2)
            && !reserved.Any(area => area.Overlaps(new OrientedRectangle(point, Vector2.Zero, 0), s.Gap + s.MinSide / 2));

        // Inside the limits and clear of their edges means every corner is inside too.
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        bool Clear(OrientedRectangle footprint) =>
            Inside(outline, footprint.Center)
            && Beyond(edges, footprint, s.LimitMargin)
            && Beyond(roads, footprint, s.RoadMargin)
            && !reserved.Any(area => footprint.Overlaps(area, s.Gap));

        var lots = PoissonDiskSampler.Sample(min, max, minRadius, maxRadius, LotAt, Open, random, SampleAttempts);

        var footprints = new List<OrientedRectangle>(lots.Count);
        foreach (var lot in lots)
        {
            if (Fit(lot, roads, s, random, Clear) is { } footprint)
                footprints.Add(footprint);
        }

        Grow(footprints, s, random, Clear);

        return footprints
            .Select(footprint => new Building(footprint, Height(Nearest(districts, footprint.Center), s, random)))
            .ToImmutableList();
    }

    private static List<District> Districts(CityLimits limits, Vector2 min, Vector2 max, BuildingSettings s, Random random)
    {
        var districts = new List<District>();
        for (var attempt = 0; districts.Count < s.DistrictCount && attempt < s.DistrictCount * 50; attempt++)
        {
            var point = min + (max - min) * new Vector2((float)random.NextDouble(), (float)random.NextDouble());
            if (limits.Contains(point))
                districts.Add(new District(point, (float)random.NextDouble(), (float)random.NextDouble()));
        }
        if (districts.Count == 0)
            districts.Add(new District((min + max) / 2, 0.5f, 0.5f));
        return districts;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static District Nearest(List<District> districts, Vector2 point)
    {
        var nearest = districts[0];
        var best = float.PositiveInfinity;
        foreach (var district in districts)
        {
            var distance = Vector2.DistanceSquared(district.Position, point);
            if (distance < best)
                (nearest, best) = (district, distance);
        }
        return nearest;
    }

    /// <summary>
    /// The rectangle in a lot: turned to the nearest road, with a random aspect, its corners on a circle a half gap
    /// inside the lot, so it keeps that gap from the rectangles of the lots around it. <c>null</c> when it cannot
    /// keep clear of the roads and limits without becoming too small.
    /// </summary>
    private static OrientedRectangle? Fit(
        PoissonDisk lot,
        (Vector2, Vector2)[] roads,
        BuildingSettings s,
        Random random,
        Func<OrientedRectangle, bool> clear)
    {
        var angle = RoadAngle(lot.Position, roads) + s.AngleJitter * (2 * (float)random.NextDouble() - 1);
        var aspect = 1 + (float)random.NextDouble() * (s.MaxAspect - 1);
        var corner = MathF.Atan(1 / aspect);
        var reach = lot.Radius - s.Gap / 2;
        var half = new Vector2(reach * MathF.Cos(corner), reach * MathF.Sin(corner));
        if (random.Next(2) == 0)
            half = new Vector2(half.Y, half.X);

        var footprint = new OrientedRectangle(lot.Position, half, angle);
        for (var step = 0; step <= ShrinkSteps; step++)
        {
            if (2 * MathF.Min(footprint.HalfExtents.X, footprint.HalfExtents.Y) < s.MinSide)
                return null;
            if (clear(footprint))
                return footprint;
            footprint = footprint.Scale(ShrinkFactor);
        }
        return null;
    }

    /// <summary>The direction of the road nearest to the point, in radians; 0 without roads.</summary>
    private static float RoadAngle(Vector2 point, (Vector2, Vector2)[] roads)
    {
        if (roads.Length == 0)
            return 0;
        var (start, end) = roads.MinBy(road => MapPicker.DistanceToSegment(point, road.Item1, road.Item2));
        var direction = end - start;
        return MathF.Atan2(direction.Y, direction.X);
    }

    /// <summary>
    /// Every footprint, in a random order, pushes each side out by as much as it can of a lot's largest radius,
    /// then half, a quarter and an eighth of it, while it keeps the gap to its neighbours and clear of the roads and
    /// limits, and stays within the largest side and aspect.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Grow(List<OrientedRectangle> footprints, BuildingSettings s, Random random, Func<OrientedRectangle, bool> clear)
    {
        if (footprints.Count == 0 || s.GrowPasses == 0)
            return;

        var cell = s.MaxSide;
        var grid = new Dictionary<(int, int), List<int>>();
        (int, int) CellOf(Vector2 point) => ((int)MathF.Floor(point.X / cell), (int)MathF.Floor(point.Y / cell));
        void Insert(int index)
        {
            var key = CellOf(footprints[index].Center);
            if (!grid.TryGetValue(key, out var list))
                grid[key] = list = new List<int>();
            list.Add(index);
        }
        for (var index = 0; index < footprints.Count; index++)
            Insert(index);

        // The farthest two footprints' centres can be and still come within the gap of each other.
        var largestReach = s.MaxSide * MathF.Sqrt(2) / 2;

        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        bool Free(int index, OrientedRectangle candidate)
        {
            var (column, row) = CellOf(candidate.Center);
            var span = (int)MathF.Ceiling((candidate.Reach + largestReach + s.Gap) / cell);
            for (var y = row - span; y <= row + span; y++)
            for (var x = column - span; x <= column + span; x++)
            {
                if (!grid.TryGetValue((x, y), out var list))
                    continue;
                foreach (var other in list)
                {
                    if (other != index && candidate.Overlaps(footprints[other], s.Gap))
                        return false;
                }
            }
            return true;
        }

        var order = Enumerable.Range(0, footprints.Count).ToArray();
        var sides = new[] { 0, 1, 2, 3 };
        var amounts = new[] { 1f, 0.5f, 0.25f, 0.125f }.Select(fraction => fraction * s.MaxLot).ToArray();
        for (var pass = 0; pass < s.GrowPasses; pass++)
        {
            random.Shuffle(order);
            foreach (var index in order)
            {
                random.Shuffle(sides);
                foreach (var side in sides)
                {
                    foreach (var amount in amounts)
                    {
                        var candidate = footprints[index].Grow(side, amount);
                        if (MathF.Max(candidate.Size.X, candidate.Size.Y) > s.MaxSide
                            || candidate.Aspect > s.MaxAspect
                            || !Free(index, candidate)
                            || !clear(candidate))
                            continue;

                        var before = CellOf(footprints[index].Center);
                        footprints[index] = candidate;
                        var after = CellOf(candidate.Center);
                        if (before != after)
                        {
                            grid[before].Remove(index);
                            Insert(index);
                        }
                        break;
                    }
                }
            }
        }
    }

    /// <summary>Mostly low, up to the district's share of the highest, skewed by squaring a uniform draw.</summary>
    private static float Height(District district, BuildingSettings s, Random random)
    {
        var draw = (float)random.NextDouble();
        return float.Lerp(s.MinHeight, s.MaxHeight, draw * draw * (0.25f + 0.75f * district.Height));
    }

    /// <summary>Whether the point is inside the outline (even-odd rule), without the allocations of <see cref="CityLimits.Contains"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static bool Inside(Vector2[] outline, Vector2 point)
    {
        var inside = false;
        for (int i = 0, j = outline.Length - 1; i < outline.Length; j = i++)
        {
            var (start, end) = (outline[j], outline[i]);
            if ((start.Y > point.Y) != (end.Y > point.Y)
                && point.X < start.X + (point.Y - start.Y) / (end.Y - start.Y) * (end.X - start.X))
                inside = !inside;
        }
        return inside;
    }

    /// <summary>Whether the point is at least <paramref name="margin"/> from every segment.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static bool Beyond((Vector2, Vector2)[] segments, Vector2 point, float margin)
    {
        foreach (var (start, end) in segments)
        {
            if (MapPicker.DistanceToSegment(point, start, end) < margin)
                return false;
        }
        return true;
    }

    /// <summary>Whether the footprint is at least <paramref name="margin"/> from every segment.</summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static bool Beyond((Vector2, Vector2)[] segments, OrientedRectangle footprint, float margin)
    {
        var reach = footprint.Reach + margin;
        foreach (var (start, end) in segments)
        {
            // Far from the centre, the footprint is far from the segment too; only near ones need the exact test.
            if (MapPicker.DistanceToSegment(footprint.Center, start, end) >= reach)
                continue;
            if (footprint.DistanceTo(start, end) < margin)
                return false;
        }
        return true;
    }

    private static (Vector2 Min, Vector2 Max) Bounds(CityLimits limits) => (
        new Vector2(limits.Points.Min(point => point.X), limits.Points.Min(point => point.Y)),
        new Vector2(limits.Points.Max(point => point.X), limits.Points.Max(point => point.Y)));

    private static Vector2 Flat(Vector3 position) => new(position.X, position.Z);
}
