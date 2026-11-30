using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// Triangles, in world space, with a normal per vertex. Triangles wind clockwise seen from the side their normals
/// face, which is what Godot draws as their front.
/// </summary>
public sealed record MeshData(ImmutableArray<Vector3> Vertices, ImmutableArray<Vector3> Normals, ImmutableArray<int> Indices)
{
    public static readonly MeshData Empty = new([], [], []);

    public bool IsEmpty => Indices.IsDefaultOrEmpty;

    /// <summary>Every triangle's three corners in turn, as a collision shape wants them.</summary>
    public IEnumerable<Vector3> Faces => Indices.Select(index => Vertices[index]);
}

/// <summary>One stretch of highway, from <paramref name="Start"/> to <paramref name="End"/> along its spine.</summary>
/// <param name="Road">The road surface, from wall to wall.</param>
/// <param name="Walls">The walls along either side, and across either end of the highway.</param>
/// <param name="Lines">The painted lines: solid along the road's edges, dashed between the lanes.</param>
/// <param name="Deck">
/// The deck the road is built on, below it: a face hanging under either wall's outer side, the underside, and a face
/// across either end of the highway. It is what shows the road has thickness, hanging over the drop.
/// </param>
/// <param name="Trim">A thin strip along the bottom of either side of the deck, standing just off it.</param>
public sealed record HighwayChunk(float Start, float End, MeshData Road, MeshData Walls, MeshData Lines, MeshData Deck, MeshData Trim);

/// <summary>
/// Builds the highway around its spine, a stretch at a time so each can be drawn and culled on its own. The road is
/// flat, at height 0; the walls stand from 0 to <see cref="HighwayLayout.WallHeight"/>; the deck hangs from 0 down to
/// −<see cref="HighwayLayout.DeckDepth"/>.
/// </summary>
public static class HighwayGeometry
{
    /// <summary>How far above the road the lines are painted, so they never flicker against it.</summary>
    public const float LineLift = 0.02f;

    /// <summary>How far the trim stands off the deck's side, so it never flickers against it.</summary>
    public const float TrimLift = 0.02f;

    /// <summary>The stretches a highway of <paramref name="length"/> is built in, each at most <paramref name="chunkLength"/> long.</summary>
    public static IEnumerable<(float Start, float End)> Ranges(float length, float chunkLength)
    {
        var step = MathF.Max(chunkLength, 1);
        for (var start = 0f; start < length; start += step)
            yield return (start, MathF.Min(start + step, length));
    }

    /// <summary>The highway from <paramref name="start"/> to <paramref name="end"/> along <paramref name="spine"/>.</summary>
    public static HighwayChunk Build(HighwaySpine spine, HighwayLayout layout, float start, float end)
    {
        var l = layout.Sanitized();
        var from = Math.Clamp(MathF.Min(start, end), 0, spine.Length);
        var to = Math.Clamp(MathF.Max(start, end), 0, spine.Length);
        var stations = Stations(spine, from, to);

        return new HighwayChunk(
            from, to,
            Road(spine, l, stations),
            Walls(spine, l, stations, from, to),
            Lines(spine, l, stations, from, to),
            Deck(spine, l, stations, from, to),
            Trim(spine, l, stations));
    }

    private static List<float> Stations(HighwaySpine spine, float from, float to)
    {
        var stations = new List<float> { from };
        stations.AddRange(spine.Distances.Where(distance => distance > from + 1e-3f && distance < to - 1e-3f));
        stations.Add(to);
        return stations;
    }

    private static MeshData Road(HighwaySpine spine, HighwayLayout layout, List<float> stations)
    {
        var buffer = new MeshBuffer();
        for (var i = 1; i < stations.Count; i++)
            Strip(buffer, spine, stations[i - 1], stations[i], -layout.HalfWidth, layout.HalfWidth, 0);
        return buffer.ToMeshData();
    }

    private static MeshData Walls(HighwaySpine spine, HighwayLayout layout, List<float> stations, float from, float to)
    {
        var buffer = new MeshBuffer();
        var inner = layout.HalfWidth;
        var outer = layout.HalfWidth + layout.WallThickness;
        foreach (var side in new[] { -1, 1 })
        {
            for (var i = 1; i < stations.Count; i++)
            {
                var (a, b) = (stations[i - 1], stations[i]);
                // The ends of each piece are inside the wall, against the next piece, so only its long faces and top are built.
                Prism(buffer, layout.WallHeight,
                    [spine.PointAt(a, side * inner), spine.PointAt(b, side * inner), spine.PointAt(b, side * outer), spine.PointAt(a, side * outer)],
                    [true, false, true, false]);
            }
        }

        if (from <= 1e-3f)
            EndCap(buffer, spine, layout, 0, -1);
        if (to >= spine.Length - 1e-3f)
            EndCap(buffer, spine, layout, spine.Length, 1);

        return buffer.ToMeshData();
    }

    private static void EndCap(MeshBuffer buffer, HighwaySpine spine, HighwayLayout layout, float distance, int outwards)
    {
        var reach = layout.HalfWidth + layout.WallThickness;
        var behind = spine.TangentAt(distance) * (outwards * layout.WallThickness);
        var a = spine.PointAt(distance, -reach);
        var b = spine.PointAt(distance, reach);
        Prism(buffer, layout.WallHeight, [a, b, b + behind, a + behind], [true, true, true, true]);
    }

    private static MeshData Lines(HighwaySpine spine, HighwayLayout layout, List<float> stations, float from, float to)
    {
        var buffer = new MeshBuffer();
        var half = layout.LineWidth / 2;

        foreach (var edge in new[] { -layout.RoadWidth / 2, layout.RoadWidth / 2 })
        {
            for (var i = 1; i < stations.Count; i++)
                Strip(buffer, spine, stations[i - 1], stations[i], edge - half, edge + half, LineLift);
        }

        var period = layout.DashLength + layout.DashGap;
        for (var lane = 1; lane < layout.LaneCount; lane++)
        {
            var offset = (lane - layout.LaneCount / 2f) * layout.LaneWidth;
            for (var dash = MathF.Floor(from / period) * period; dash < to; dash += period)
            {
                var a = MathF.Max(dash, from);
                var b = MathF.Min(dash + layout.DashLength, to);
                if (b > a + 1e-3f)
                    Strip(buffer, spine, a, b, offset - half, offset + half, LineLift);
            }
        }

        return buffer.ToMeshData();
    }

    private static MeshData Deck(HighwaySpine spine, HighwayLayout layout, List<float> stations, float from, float to)
    {
        var buffer = new MeshBuffer();
        var outer = layout.HalfWidth + layout.WallThickness;
        foreach (var side in new[] { -1, 1 })
        {
            for (var i = 1; i < stations.Count; i++)
                Side(buffer, spine, stations[i - 1], stations[i], side * outer, side, -layout.DeckDepth, 0);
        }

        for (var i = 1; i < stations.Count; i++)
            Strip(buffer, spine, stations[i - 1], stations[i], -outer, outer, -layout.DeckDepth, -Vector3.UnitY);

        foreach (var (distance, outwards, at) in new[] { (0f, -1, from <= 1e-3f), (spine.Length, 1, to >= spine.Length - 1e-3f) })
        {
            if (!at)
                continue;
            var a = spine.PointAt(distance, -outer);
            var b = spine.PointAt(distance, outer);
            var tangent = spine.TangentAt(distance) * outwards;
            buffer.Quad(Lift(a, 0), Lift(b, 0), Lift(b, -layout.DeckDepth), Lift(a, -layout.DeckDepth), new Vector3(tangent.X, 0, tangent.Y));
        }

        return buffer.ToMeshData();
    }

    private static MeshData Trim(HighwaySpine spine, HighwayLayout layout, List<float> stations)
    {
        var buffer = new MeshBuffer();
        var offset = layout.HalfWidth + layout.WallThickness + TrimLift;
        var bottom = -layout.DeckDepth;
        var top = MathF.Min(bottom + layout.TrimHeight, 0);
        foreach (var side in new[] { -1, 1 })
        {
            for (var i = 1; i < stations.Count; i++)
                Side(buffer, spine, stations[i - 1], stations[i], side * offset, side, bottom, top);
        }

        return buffer.ToMeshData();
    }

    /// <summary>
    /// An upright face from <paramref name="a"/> to <paramref name="b"/> along the spine, at <paramref name="offset"/>
    /// to its side, from <paramref name="bottom"/> to <paramref name="top"/>, facing away from the road towards
    /// <paramref name="side"/>.
    /// </summary>
    private static void Side(MeshBuffer buffer, HighwaySpine spine, float a, float b, float offset, int side, float bottom, float top)
    {
        var outward = Vector2.Normalize(spine.NormalAt(a) + spine.NormalAt(b)) * side;
        var (p, q) = (spine.PointAt(a, offset), spine.PointAt(b, offset));
        buffer.Quad(Lift(p, bottom), Lift(q, bottom), Lift(q, top), Lift(p, top), new Vector3(outward.X, 0, outward.Y));
    }

    /// <summary>A flat strip from <paramref name="a"/> to <paramref name="b"/> along the spine, between two offsets.</summary>
    private static void Strip(MeshBuffer buffer, HighwaySpine spine, float a, float b, float left, float right, float height) =>
        Strip(buffer, spine, a, b, left, right, height, Vector3.UnitY);

    /// <summary>A flat strip as above, facing <paramref name="normal"/>: up, or down for an underside.</summary>
    private static void Strip(MeshBuffer buffer, HighwaySpine spine, float a, float b, float left, float right, float height, Vector3 normal)
    {
        buffer.Quad(
            Lift(spine.PointAt(a, left), height), Lift(spine.PointAt(a, right), height),
            Lift(spine.PointAt(b, right), height), Lift(spine.PointAt(b, left), height),
            normal);
    }

    /// <summary>
    /// A block standing on the ground quad <paramref name="corners"/>, from 0 to <paramref name="height"/>: its top,
    /// and the side above each edge from one corner to the next that <paramref name="sides"/> asks for.
    /// </summary>
    internal static void Prism(MeshBuffer buffer, float height, Vector2[] corners, bool[] sides)
    {
        var centre = (corners[0] + corners[1] + corners[2] + corners[3]) / 4;
        for (var i = 0; i < 4; i++)
        {
            if (!sides[i])
                continue;
            var (p, q) = (corners[i], corners[(i + 1) % 4]);
            var edge = q - p;
            if (edge.LengthSquared() < 1e-10f)
                continue;
            var outward = Vector2.Normalize(new Vector2(edge.Y, -edge.X));
            if (Vector2.Dot(outward, (p + q) / 2 - centre) < 0)
                outward = -outward;
            buffer.Quad(Lift(p, 0), Lift(q, 0), Lift(q, height), Lift(p, height), new Vector3(outward.X, 0, outward.Y));
        }

        buffer.Quad(Lift(corners[0], height), Lift(corners[1], height), Lift(corners[2], height), Lift(corners[3], height), Vector3.UnitY);
    }

    internal static Vector3 Lift(Vector2 point, float height) => new(point.X, height, point.Y);
}
