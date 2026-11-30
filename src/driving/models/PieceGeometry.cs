using System.Numerics;
using static InteractiveFiction.Driving.Models.HighwayGeometry;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// Builds a <see cref="RoadPiece"/>, a stretch at a time, as <see cref="HighwayGeometry"/> builds a plain highway: the
/// road surface at height 0, walls from 0 to <see cref="HighwayLayout.WallHeight"/>, lines just above the road, and the
/// deck hanging below with the trim along the bottom of its sides. The edges, walls and lines follow the piece's tapers,
/// so the same builder draws a plain road, a split, a merge and a road that widens.
/// </summary>
public static class PieceGeometry
{
    /// <summary>The stretches a piece is built in, each at most <paramref name="chunkLength"/> long; one for a piece of no length.</summary>
    public static IEnumerable<(float From, float To)> Ranges(RoadPiece piece, float chunkLength)
    {
        if (piece.Length < 1e-3f)
        {
            yield return (piece.From, piece.To);
            yield break;
        }

        foreach (var (start, end) in HighwayGeometry.Ranges(piece.Length, chunkLength))
            yield return (piece.From + start, piece.From + end);
    }

    /// <summary>The piece from <paramref name="from"/> to <paramref name="to"/> into its frame, clamped to the piece.</summary>
    public static HighwayChunk Build(RoadPiece piece, HighwayLayout layout, float from, float to)
    {
        var l = layout.Sanitized();
        var frame = piece.Frame;
        var a = Math.Clamp(MathF.Min(from, to), piece.From, piece.To);
        var b = Math.Clamp(MathF.Max(from, to), piece.From, piece.To);
        var startsHere = a <= piece.From + 1e-3f;
        var endsHere = b >= piece.To - 1e-3f;

        var (low, high) = (frame.SpineDistance(a), frame.SpineDistance(b));
        if (low > high)
            (low, high) = (high, low);
        var stations = new List<float> { low };
        stations.AddRange(frame.Spine.Distances.Where(d => d > low + 1e-3f && d < high - 1e-3f));
        if (high > low + 1e-4f)
            stations.Add(high);

        var road = new MeshBuffer();
        var walls = new MeshBuffer();
        var lines = new MeshBuffer();
        var deck = new MeshBuffer();
        var trim = new MeshBuffer();
        var context = new Context(frame, l, stations);

        foreach (var element in piece.Elements)
        {
            switch (element)
            {
                case SurfaceElement surface:
                    context.Band(road, surface.Low, surface.High, 0, Vector3.UnitY);
                    context.Band(deck, surface.Low, surface.High, -l.DeckDepth, -Vector3.UnitY);
                    break;
                case WallElement wall:
                    Wall(context, wall, walls, deck, trim, startsHere ? piece.From : null, endsHere ? piece.To : null);
                    break;
                case LineElement line:
                    Line(context, line, lines, low, high);
                    break;
                case CapElement cap when cap.AtEnd ? endsHere : startsHere:
                    Cap(context, cap, cap.AtEnd ? piece.To : piece.From, walls, deck);
                    break;
                case NoseElement nose when (startsHere || nose.At >= a - 1e-3f) && (endsHere || nose.At < b - 1e-3f):
                    Nose(context, nose, walls);
                    break;
            }
        }

        return new HighwayChunk(a, b, road.ToMeshData(), walls.ToMeshData(), lines.ToMeshData(), deck.ToMeshData(), trim.ToMeshData());
    }

    private static void Wall(Context c, WallElement wall, MeshBuffer walls, MeshBuffer deck, MeshBuffer trim, float? start, float? end)
    {
        var l = c.Layout;
        var outer = wall.Inner + wall.Outward * l.WallThickness;
        var lifted = wall.Inner + wall.Outward * (l.WallThickness + TrimLift);
        for (var i = 1; i < c.Stations.Count; i++)
        {
            var (d0, d1) = (c.Stations[i - 1], c.Stations[i]);
            var (t0, t1) = (c.Frame.T(d0), c.Frame.T(d1));

            // The ends of each piece are inside the wall, against the next piece, unless the wall starts or stops here.
            var capAt0 = (wall.CapStart && start is { } s0 && MathF.Abs(t0 - s0) < 1e-3f) || (wall.CapEnd && end is { } e0 && MathF.Abs(t0 - e0) < 1e-3f);
            var capAt1 = (wall.CapStart && start is { } s1 && MathF.Abs(t1 - s1) < 1e-3f) || (wall.CapEnd && end is { } e1 && MathF.Abs(t1 - e1) < 1e-3f);
            var inner0 = c.Point(d0, wall.Inner);
            var inner1 = c.Point(d1, wall.Inner);
            var outer0 = c.Point(d0, outer);
            var outer1 = c.Point(d1, outer);
            Prism(walls, l.WallHeight, [inner0, inner1, outer1, outer0], [true, capAt1, true, capAt0]);

            c.Side(deck, outer0, outer1, d0, d1, wall.Outward, -l.DeckDepth, 0);
            c.Side(trim, c.Point(d0, lifted), c.Point(d1, lifted), d0, d1, wall.Outward, -l.DeckDepth, MathF.Min(-l.DeckDepth + l.TrimHeight, 0));
            c.Quad(deck, inner0, inner1, outer1, outer0, -l.DeckDepth, -Vector3.UnitY);
            if (capAt0)
                c.Upright(deck, inner0, outer0, -c.Spine.TangentAt(d0), -l.DeckDepth, 0);
            if (capAt1)
                c.Upright(deck, inner1, outer1, c.Spine.TangentAt(d1), -l.DeckDepth, 0);
        }
    }

    private static void Line(Context c, LineElement line, MeshBuffer lines, float low, float high)
    {
        var half = c.Layout.LineWidth / 2;
        if (!line.Dashed)
        {
            c.Band(lines, line.Offset - half, line.Offset + half, LineLift, Vector3.UnitY);
            return;
        }

        var l = c.Layout;
        var period = l.DashLength + l.DashGap;
        for (var dash = MathF.Floor(low / period) * period; dash < high; dash += period)
        {
            var a = MathF.Max(dash, low);
            var b = MathF.Min(dash + l.DashLength, high);
            if (b <= a + 1e-3f)
                continue;
            var (ta, tb) = (c.Frame.T(a), c.Frame.T(b));
            var (oa, ob) = (line.Offset.At(ta), line.Offset.At(tb));
            c.Quad(lines, c.Spine.PointAt(a, oa - half), c.Spine.PointAt(a, oa + half), c.Spine.PointAt(b, ob + half), c.Spine.PointAt(b, ob - half), LineLift, Vector3.UnitY);
        }
    }

    private static void Cap(Context c, CapElement cap, float t, MeshBuffer walls, MeshBuffer deck)
    {
        var l = c.Layout;
        var d = c.Frame.SpineDistance(t);
        var outwards = c.Frame.Forward(t) * (cap.AtEnd ? 1 : -1);
        var behind = outwards * l.WallThickness;
        var a = c.Spine.PointAt(d, cap.Low);
        var b = c.Spine.PointAt(d, cap.High);
        Prism(walls, l.WallHeight, [a, b, b + behind, a + behind], [true, true, true, true]);
        c.Upright(deck, a, b, outwards, -l.DeckDepth, 0);
    }

    /// <summary>The number of faces round a <see cref="NoseElement"/>'s half round.</summary>
    private const int NoseFaces = 16;

    private static void Nose(Context c, NoseElement nose, MeshBuffer walls)
    {
        var height = c.Layout.WallHeight;
        var radius = MathF.Max(nose.Radius, 0.01f);
        var centre = c.Frame.PointAt(nose.At, nose.Offset);
        var ahead = -c.Frame.Forward(nose.At);
        var side = c.Frame.Normal(nose.At);
        Vector2 Round(float angle) => centre + (ahead * MathF.Cos(angle) + side * MathF.Sin(angle)) * radius;

        for (var i = 0; i < NoseFaces; i++)
        {
            var (a0, a1) = (Angle(i), Angle(i + 1));
            var (p, q) = (Round(a0), Round(a1));
            var facing = Vector2.Normalize(ahead * MathF.Cos((a0 + a1) / 2) + side * MathF.Sin((a0 + a1) / 2));
            c.Upright(walls, p, q, facing, 0, height);
        }

        // The top, in strips across the half round from one side to the other.
        for (var i = NoseFaces / 2; i < NoseFaces; i++)
        {
            var (a0, a1) = (Angle(i), Angle(i + 1));
            c.Quad(walls, Round(a0), Round(a1), Round(-a1), Round(-a0), height, Vector3.UnitY);
        }

        static float Angle(int face) => -MathF.PI / 2 + MathF.PI * face / NoseFaces;
    }

    private sealed record Context(RoadFrame Frame, HighwayLayout Layout, List<float> Stations)
    {
        public HighwaySpine Spine => Frame.Spine;

        public Vector2 Point(float spineDistance, Taper offset) => Spine.PointAt(spineDistance, offset.At(Frame.T(spineDistance)));

        /// <summary>A flat strip between two tapers along every station, at <paramref name="height"/>.</summary>
        public void Band(MeshBuffer buffer, Taper low, Taper high, float height, Vector3 normal)
        {
            for (var i = 1; i < Stations.Count; i++)
            {
                var (d0, d1) = (Stations[i - 1], Stations[i]);
                Quad(buffer, Point(d0, low), Point(d0, high), Point(d1, high), Point(d1, low), height, normal);
            }
        }

        public void Quad(MeshBuffer buffer, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float height, Vector3 normal) =>
            buffer.Quad(Lift(a, height), Lift(b, height), Lift(c, height), Lift(d, height), normal);

        /// <summary>An upright face from <paramref name="p"/> to <paramref name="q"/>, facing away from the road towards <paramref name="side"/>.</summary>
        public void Side(MeshBuffer buffer, Vector2 p, Vector2 q, float d0, float d1, int side, float bottom, float top)
        {
            var edge = q - p;
            var outward = edge.LengthSquared() > 1e-10f
                ? Vector2.Normalize(new Vector2(edge.Y, -edge.X))
                : Spine.NormalAt(d0);
            if (Vector2.Dot(outward, (Spine.NormalAt(d0) + Spine.NormalAt(d1)) * side) < 0)
                outward = -outward;
            Upright(buffer, p, q, outward, bottom, top);
        }

        public void Upright(MeshBuffer buffer, Vector2 p, Vector2 q, Vector2 facing, float bottom, float top)
        {
            if (Vector2.DistanceSquared(p, q) < 1e-10f || top <= bottom)
                return;
            buffer.Quad(Lift(p, bottom), Lift(q, bottom), Lift(q, top), Lift(p, top), new Vector3(facing.X, 0, facing.Y));
        }
    }
}
