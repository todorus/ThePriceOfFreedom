using System.Collections.Immutable;
using System.Numerics;
using BlipsAndBlops.Geometry;
using BlipsAndBlops.Sampling;

namespace InteractiveFiction.Driving.Models;

/// <summary>Which side of the highway a tower stands on.</summary>
public enum HighwaySide
{
    /// <summary>Between the highway and the camera: screen down.</summary>
    Near,

    /// <summary>Beyond the highway: screen up.</summary>
    Far,
}

/// <summary>One of the towers along the highway: a block standing on its footprint, from the ground to its roof.</summary>
/// <param name="Footprint">The ground it stands on, as (X, Z) of the world.</param>
/// <param name="Bottom">The height of the ground it stands on; the road is at 0.</param>
/// <param name="Top">The height of its roof.</param>
/// <param name="Side">Which side of the highway it stands on.</param>
public sealed record Tower(OrientedRectangle Footprint, float Bottom, float Top, HighwaySide Side)
{
    /// <summary>The section of road it lines.</summary>
    public int Section { get; init; }

    /// <summary>How tall it is.</summary>
    public float Height => Top - Bottom;
}

/// <summary>
/// Lines the highway with towers, standing on the ground far below it. The road between either end, and
/// <see cref="SkylineSettings.EndPadding"/> past them, is cut into blocks with cross streets between them. Every block,
/// on either side, is laid out in road coordinates: distance along the spine and offset away from it. There a block's
/// side is a plain strip, from <see cref="SkylineSettings.Clearance"/> past the wall out to the band's depth, so keeping
/// clear of the road is keeping above an offset. Each block is a district of its own, with its own lot size and
/// height.
/// <list type="number">
/// <item><b>Lots.</b> Blue noise over the strip (<see cref="PoissonDiskSampler"/>), the radius from the block, no
/// larger than half the strip's depth, so a narrow strip still holds a row of towers.</item>
/// <item><b>Fit.</b> A rectangle square to the road in every lot, with a random aspect, shrunk to fit the strip.</item>
/// <item><b>Grow.</b> Every rectangle pushes its sides out until it meets the gap to a neighbour, the strip, or its
/// largest size or aspect.</item>
/// <item><b>Heights.</b> Mostly low, scaled by the block's height.</item>
/// <item><b>Place.</b> Every rectangle is turned to the road where it stands. Where the road bends, one that comes
/// closer to the road than the strip allows moves out, and one that comes within the gap of a tower already placed is
/// left out.</item>
/// </list>
/// The towers on the near side are kept under the line of sight to the highway (<see cref="SightClearance"/>), so
/// their roofs pass along the bottom of the screen without ever hiding the road. The same drive and settings always
/// give the same skyline.
/// </summary>
public static class Skyline
{
    private const int SampleAttempts = 12;

    // The sampler starts one lot per cell four of the largest lots wide, and a near strip is shallower than that: most
    // of its tries land past the strip, so it needs many.
    private const int SeedAttempts = 24;
    private const int ShrinkSteps = 6;
    private const float ShrinkFactor = 0.8f;

    /// <summary>The towers along <paramref name="drive"/>'s road, as far as it is built.</summary>
    public static ImmutableList<Tower> Generate(Drive drive, SkylineSettings settings) =>
        Extend([], drive.Network, drive.Settings, settings, drive.Start.Section);

    /// <summary>
    /// <paramref name="towers"/>, without those of sections no longer on <paramref name="network"/>, and with the towers of
    /// every section that has none yet. A section is lined like a highway of its own, as wide as it is. Past an end no
    /// road will ever lead on from, the start of the road or a road merging in and the end past the target, the city goes
    /// on; a branch, or a road merging in, joins a road that is not built until the bike takes its fork, so its end is
    /// not lined past. A new tower that would stand on another road, or too close to a tower already standing, is left
    /// out, and so is a tower already standing that a newly built road runs through.
    /// </summary>
    /// <param name="startSection">The section the drive starts on: it is lined as the highway of a drive that never splits.</param>
    public static ImmutableList<Tower> Extend(
        ImmutableList<Tower> towers, RouteNetwork network, DrivingSettings driving, SkylineSettings settings, int startSection)
    {
        var s = settings.Sanitized();
        var kept = towers.Where(tower => network.Sections.ContainsKey(tower.Section)).ToList();
        var lined = kept.Select(tower => tower.Section).ToHashSet();
        var grid = new Dictionary<(int, int), List<Tower>>();
        foreach (var tower in kept)
            File(grid, tower);
        var added = network.Sections.Values.Where(section => !lined.Contains(section.Id)).ToList();
        if (added.Count == 0)
            return kept.ToImmutableList();

        // A tower lined before the road through it was built: it stands well ahead of the bike, out of sight.
        kept.RemoveAll(tower => OnRoad(added, network.Layout, tower.Section, tower, s.Clearance));
        grid.Clear();
        foreach (var tower in kept)
            File(grid, tower);

        foreach (var section in added)
        {
            var seed = section.Id == startSection ? s.Seed : BlockSeed(s.Seed, section.Id, HighwaySide.Far) & int.MaxValue;
            var spine = section.Frame.Spine;
            var openStart = !network.Before(section.Id).Any();
            // A trunk ends the road only where it is closed across its end: the one to the target. One the road through
            // the next split is not built on from yet still leads on.
            var openEnd = section.Role == SectionRole.Trunk && network.Pieces.Any(piece =>
                piece.Owner == section.Id && piece.Elements.OfType<CapElement>().Any(cap => cap.AtEnd));
            var (padStart, padEnd) = section.Frame.Direction == TravelDirection.Left ? (openEnd, openStart) : (openStart, openEnd);
            var mine = Line(spine, network.Layout with { LaneCount = section.Lanes }, driving, s with { Seed = seed },
                padStart ? s.EndPadding : 0, padEnd ? s.EndPadding : 0);
            foreach (var tower in mine)
            {
                // Within its own section a tower already keeps clear of the others; another section's it may not.
                if (OnRoad(network.Sections.Values, network.Layout, section.Id, tower, s.Clearance) || Crowds(grid, section.Id, tower, s.Gap))
                    continue;
                var placed = tower with { Section = section.Id };
                kept.Add(placed);
                File(grid, placed);
            }
        }

        return kept.ToImmutableList();
    }

    /// <summary>The towers along one highway, from <paramref name="padStart"/> before its spine's start to <paramref name="padEnd"/> past its end.</summary>
    private static List<Tower> Line(
        HighwaySpine spine, HighwayLayout layout, DrivingSettings driving, SkylineSettings s, float padStart, float padEnd)
    {
        var inner = layout.HalfWidth + layout.WallThickness + s.Clearance;
        var sight = new SightClearance(
            spine, layout, driving.Camera, driving.Bike.Sanitized().MaxSpeed, s.WidestScreen, s.SightMargin);

        var towers = new List<Tower>();
        var blocks = new Random(s.Seed);
        var index = 0;
        for (var start = -padStart; start < spine.Length + padEnd; index++)
        {
            var length = s.BlockLength * (1 + s.BlockJitter * (2 * (float)blocks.NextDouble() - 1));
            // The last block stops where the city along this road does.
            var end = MathF.Min(start + length, spine.Length + padEnd);
            foreach (var side in new[] { HighwaySide.Near, HighwaySide.Far })
                Block(towers, spine, sight, s, new Strip(start, end, inner, side == HighwaySide.Near ? s.NearDepth : s.FarDepth), side, index);
            start = end + s.StreetWidth;
        }

        return towers;
    }

    /// <summary>
    /// Whether <paramref name="tower"/> stands within <paramref name="clearance"/> of one of <paramref name="sections"/>
    /// other than its own, <paramref name="own"/>.
    /// </summary>
    private static bool OnRoad(IEnumerable<RoadSection> sections, HighwayLayout layout, int own, Tower tower, float clearance)
    {
        var footprint = tower.Footprint;
        var points = footprint.Corners.Append(footprint.Center).ToArray();
        var (minX, maxX) = (points.Min(p => p.X), points.Max(p => p.X));
        foreach (var section in sections)
        {
            if (section.Id == own)
                continue;
            var spine = section.Frame.Spine;
            var reach = section.Reach(layout) + clearance;
            if (maxX < spine.Points.Min(p => p.X) - reach || minX > spine.Points.Max(p => p.X) + reach)
                continue;
            foreach (var point in points)
            {
                var projected = spine.Project(point);
                if (projected.Distance > 1e-3f && projected.Distance < spine.Length - 1e-3f && MathF.Abs(projected.Offset) < reach)
                    return true;
            }

            // A road that crosses the footprint without any of its corners on it.
            for (var d = 0f; d <= spine.Length; d += spine.Spacing)
            {
                var local = spine.PositionAt(d) - footprint.Center;
                if (MathF.Abs(Vector2.Dot(local, footprint.Along)) <= footprint.HalfExtents.X
                    && MathF.Abs(Vector2.Dot(local, footprint.Across)) <= footprint.HalfExtents.Y)
                    return true;
            }
        }

        return false;
    }

    private const float Cell = 100;

    private static (int, int) CellOf(Vector2 point) => ((int)MathF.Floor(point.X / Cell), (int)MathF.Floor(point.Y / Cell));

    private static void File(Dictionary<(int, int), List<Tower>> grid, Tower tower)
    {
        var cell = CellOf(tower.Footprint.Center);
        if (!grid.TryGetValue(cell, out var list))
            grid[cell] = list = [];
        list.Add(tower);
    }

    /// <summary>Whether <paramref name="tower"/> comes within <paramref name="gap"/> of a tower of another section.</summary>
    private static bool Crowds(Dictionary<(int, int), List<Tower>> grid, int own, Tower tower, float gap)
    {
        var (x, y) = CellOf(tower.Footprint.Center);
        for (var i = x - 1; i <= x + 1; i++)
        for (var j = y - 1; j <= y + 1; j++)
        {
            if (!grid.TryGetValue((i, j), out var list))
                continue;
            foreach (var other in list)
            {
                if (other.Section != own
                    && Vector2.DistanceSquared(other.Footprint.Center, tower.Footprint.Center)
                    <= MathF.Pow(other.Footprint.Reach + tower.Footprint.Reach + gap, 2)
                    && other.Footprint.Overlaps(tower.Footprint, gap))
                    return true;
            }
        }

        return false;
    }

    /// <summary>One side of a block in road coordinates: along the spine from start to end, and away from it.</summary>
    private readonly record struct Strip(float Start, float End, float Inner, float Depth)
    {
        public float Outer => Inner + Depth;

        public Vector2 Min => new(Start, Inner);

        public Vector2 Max => new(End, Outer);

        /// <summary>Whether the rectangle, square to the road, lies inside the strip.</summary>
        public bool Holds(OrientedRectangle rectangle) =>
            rectangle.Center.X - rectangle.HalfExtents.X >= Start - 1e-3f
            && rectangle.Center.X + rectangle.HalfExtents.X <= End + 1e-3f
            && rectangle.Center.Y - rectangle.HalfExtents.Y >= Inner - 1e-3f
            && rectangle.Center.Y + rectangle.HalfExtents.Y <= Outer + 1e-3f;
    }

    private static void Block(
        List<Tower> towers, HighwaySpine spine, SightClearance sight, SkylineSettings s, Strip strip, HighwaySide side, int index)
    {
        if (strip.Depth < s.MinSide || strip.End - strip.Start < s.MinSide)
            return;

        var random = new Random(BlockSeed(s.Seed, index, side));
        var maxLot = MathF.Min(s.MaxLot, strip.Depth / 2);
        var minLot = MathF.Min(s.MinLot, maxLot);
        var lot = float.Lerp(minLot, maxLot, (float)random.NextDouble());
        var height = (float)random.NextDouble();

        var margin = s.MinSide / 2;
        var lots = PoissonDiskSampler.Sample(
            strip.Min,
            strip.Max,
            MathF.Max(minLot * (1 - s.LotJitter), 0.01f),
            MathF.Max(maxLot * (1 + s.LotJitter), 0.01f),
            _ => lot * (1 + s.LotJitter * (2 * (float)random.NextDouble() - 1)),
            point => point.X >= strip.Start + margin && point.X <= strip.End - margin
                && point.Y >= strip.Inner + margin && point.Y <= strip.Outer - margin,
            random,
            SampleAttempts,
            SeedAttempts);

        var rectangles = new List<OrientedRectangle>(lots.Count);
        foreach (var disk in lots)
        {
            if (Fit(disk, strip, s, random) is { } rectangle)
                rectangles.Add(rectangle);
        }

        Grow(rectangles, strip, s, maxLot, random);

        var sign = side == HighwaySide.Near ? -1 : 1;
        foreach (var rectangle in rectangles)
        {
            if (Place(spine, rectangle, strip.Inner, sign) is not { } footprint
                || towers.Any(tower => tower.Footprint.Overlaps(footprint, s.Gap)))
                continue;

            var draw = (float)random.NextDouble();
            var bottom = -s.GroundDepth;
            var top = bottom + float.Lerp(s.MinHeight, s.MaxHeight, draw * draw * (0.25f + 0.75f * height));
            if (side == HighwaySide.Near)
                top = MathF.Min(top, sight.Ceiling(footprint) - s.RoofJitter * (float)random.NextDouble());
            if (top > bottom + 1)
                towers.Add(new Tower(footprint, bottom, top, side));
        }
    }

    /// <summary>
    /// The rectangle in a lot, square to the road: a random aspect, its corners on a circle half a gap inside the lot,
    /// shrunk until it fits the strip. <c>null</c> when it would become too small.
    /// </summary>
    private static OrientedRectangle? Fit(PoissonDisk lot, Strip strip, SkylineSettings s, Random random)
    {
        var aspect = 1 + (float)random.NextDouble() * (s.MaxAspect - 1);
        var corner = MathF.Atan(1 / aspect);
        var reach = lot.Radius - s.Gap / 2;
        var half = new Vector2(reach * MathF.Cos(corner), reach * MathF.Sin(corner));
        if (random.Next(2) == 0)
            half = new Vector2(half.Y, half.X);

        var rectangle = new OrientedRectangle(lot.Position, half, 0);
        for (var step = 0; step <= ShrinkSteps; step++)
        {
            if (2 * MathF.Min(rectangle.HalfExtents.X, rectangle.HalfExtents.Y) < s.MinSide)
                return null;
            if (strip.Holds(rectangle))
                return rectangle;
            rectangle = rectangle.Scale(ShrinkFactor);
        }
        return null;
    }

    /// <summary>
    /// <see cref="SkylineSettings.GrowPasses"/> times, in a random order, every rectangle pushes each side out by as much
    /// as it can of a lot's largest radius, then half, a quarter and an eighth of it, while it keeps the gap to the
    /// others, stays in the strip, and stays within the largest side and aspect. A block holds a few dozen at most, so
    /// every rectangle is checked against every other.
    /// </summary>
    private static void Grow(List<OrientedRectangle> rectangles, Strip strip, SkylineSettings s, float maxLot, Random random)
    {
        var order = Enumerable.Range(0, rectangles.Count).ToArray();
        var sides = new[] { 0, 1, 2, 3 };
        var amounts = new[] { 1f, 0.5f, 0.25f, 0.125f }.Select(fraction => fraction * maxLot).ToArray();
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
                        var candidate = rectangles[index].Grow(side, amount);
                        if (MathF.Max(candidate.Size.X, candidate.Size.Y) > s.MaxSide
                            || candidate.Aspect > s.MaxAspect
                            || !strip.Holds(candidate)
                            || rectangles.Where((other, at) => at != index && candidate.Overlaps(other, s.Gap)).Any())
                            continue;
                        rectangles[index] = candidate;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// The rectangle from road coordinates to the world, turned to the road at its middle. Where the road bends towards
    /// it, its corners can come closer to the road than <paramref name="inner"/>; then it moves out until they do not.
    /// <c>null</c> when it cannot.
    /// </summary>
    private static OrientedRectangle? Place(HighwaySpine spine, OrientedRectangle rectangle, float inner, int sign)
    {
        var along = rectangle.Center.X;
        var at = Math.Clamp(along, 0, spine.Length);
        var tangent = spine.TangentAt(at);
        var normal = HighwaySpine.Normal(tangent) * sign;
        var footprint = new OrientedRectangle(
            PointAt(spine, along, sign * rectangle.Center.Y), rectangle.HalfExtents, MathF.Atan2(tangent.Y, tangent.X));

        for (var step = 0; step < 3; step++)
        {
            var closest = footprint.Corners.Min(corner => Offset(spine, corner, along) * sign);
            if (closest >= inner - 1e-3f)
                return footprint;
            footprint = footprint with { Center = footprint.Center + normal * (inner - closest + 0.05f) };
        }
        return null;
    }

    /// <summary>How far to the side of the spine a point is, positive screen up; past either end, as if the spine ran on straight.</summary>
    private static float Offset(HighwaySpine spine, Vector2 point, float hint)
    {
        var projected = spine.Project(point, Math.Clamp(hint, 0, spine.Length));
        if (projected.Distance > 1e-3f && projected.Distance < spine.Length - 1e-3f)
            return projected.Offset;
        var end = projected.Distance <= 1e-3f ? 0 : spine.Length;
        return Vector2.Dot(point - spine.PositionAt(end), spine.NormalAt(end));
    }

    /// <summary>
    /// The point <paramref name="distance"/> along the spine and <paramref name="offset"/> to its side; before its
    /// start and past its end, the spine runs on straight.
    /// </summary>
    public static Vector2 PointAt(HighwaySpine spine, float distance, float offset)
    {
        var at = Math.Clamp(distance, 0, spine.Length);
        return spine.PointAt(at, offset) + spine.TangentAt(at) * (distance - at);
    }

    /// <summary>A seed for one block on one side, the same in every run (unlike <see cref="HashCode"/>).</summary>
    private static int BlockSeed(int seed, int block, HighwaySide side) =>
        unchecked((seed * 73856093) ^ (block * 19349663) ^ ((int)side * 83492791 + 1));
}
