using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>Where a point lies relative to a spine: how far along it, and how far to its side.</summary>
/// <param name="Distance">The distance along the spine, from its start.</param>
/// <param name="Offset">The distance to the side, along <see cref="HighwaySpine.NormalAt"/>: positive is screen up.</param>
public readonly record struct SpinePoint(float Distance, float Offset);

/// <summary>
/// The centre line a highway is built around, on the ground plane as (X, Z) of the world. It is a curve resampled at
/// even <see cref="Spacing"/>, so any distance along it is found at once. Its <see cref="NormalAt">normal</see> points
/// to the far side of the road from the camera, which is screen up whichever way the journey runs.
/// </summary>
public sealed record HighwaySpine
{
    private const int DenseSteps = 16;
    private const int ProjectionWindow = 8;

    private readonly ImmutableArray<Vector2> _tangents;

    private HighwaySpine(ImmutableArray<Vector2> points, ImmutableArray<float> distances, float spacing)
        : this(points, distances, spacing, Tangents(points))
    {
    }

    private HighwaySpine(ImmutableArray<Vector2> points, ImmutableArray<float> distances, float spacing, ImmutableArray<Vector2> tangents)
    {
        Points = points;
        Distances = distances;
        Spacing = spacing;
        _tangents = tangents;
    }

    /// <summary>
    /// This spine, running in exactly <paramref name="start"/> at its start and <paramref name="end"/> at its end, where
    /// given. A road that carries on from another runs on from the other's own direction, so their normals, and every
    /// edge, wall and line offset along them, meet without a crack.
    /// </summary>
    public HighwaySpine WithEnds(Vector2? start = null, Vector2? end = null)
    {
        var tangents = _tangents.ToBuilder();
        if (start is { } first && first.LengthSquared() > 1e-12f)
            tangents[0] = Vector2.Normalize(first);
        if (end is { } last && last.LengthSquared() > 1e-12f)
            tangents[^1] = Vector2.Normalize(last);
        return new HighwaySpine(Points, Distances, Spacing, tangents.MoveToImmutable());
    }

    /// <summary>The samples along the curve, <see cref="Spacing"/> apart; the last one may be closer.</summary>
    public ImmutableArray<Vector2> Points { get; }

    /// <summary>How far along the curve each of <see cref="Points"/> is.</summary>
    public ImmutableArray<float> Distances { get; }

    /// <summary>The distance between two samples.</summary>
    public float Spacing { get; }

    /// <summary>How long the spine is.</summary>
    public float Length => Distances[^1];

    /// <summary>
    /// The spine of a smooth curve (Catmull-Rom) through <paramref name="controlPoints"/>, sampled every
    /// <paramref name="spacing"/>, and cut off at <paramref name="length"/> when the curve is longer.
    /// </summary>
    /// <exception cref="ArgumentException">Fewer than two control points, or a spacing that is not positive.</exception>
    public static HighwaySpine Through(IReadOnlyList<Vector2> controlPoints, float spacing, float? length = null)
    {
        if (controlPoints.Count < 2)
            throw new ArgumentException("A spine needs at least two control points.", nameof(controlPoints));
        if (!(spacing > 0))
            throw new ArgumentException("A spine's spacing must be positive.", nameof(spacing));

        var dense = Dense(controlPoints);
        var total = 0f;
        var lengths = new float[dense.Count];
        for (var i = 1; i < dense.Count; i++)
            lengths[i] = total += Vector2.Distance(dense[i - 1], dense[i]);

        var limit = length is { } wanted ? MathF.Min(MathF.Max(wanted, 0), total) : total;
        var points = ImmutableArray.CreateBuilder<Vector2>();
        var distances = ImmutableArray.CreateBuilder<float>();
        var segment = 1;
        for (var k = 0; ; k++)
        {
            var at = MathF.Min(k * spacing, limit);
            while (segment < dense.Count - 1 && lengths[segment] < at)
                segment++;
            var span = lengths[segment] - lengths[segment - 1];
            var t = span > 0 ? (at - lengths[segment - 1]) / span : 0;
            points.Add(Vector2.Lerp(dense[segment - 1], dense[segment], t));
            distances.Add(at);
            if (at >= limit)
                break;
        }

        // A trailing sample right on top of the one before it gives no direction.
        if (points.Count > 2 && distances[^1] - distances[^2] < spacing * 1e-3f)
        {
            points.RemoveAt(points.Count - 2);
            distances.RemoveAt(distances.Count - 2);
        }

        if (points.Count < 2)
        {
            points.Add(points[0] + Vector2.Normalize(controlPoints[1] - controlPoints[0]) * spacing * 1e-3f);
            distances.Add(spacing * 1e-3f);
        }

        return new HighwaySpine(points.ToImmutable(), distances.ToImmutable(), spacing);
    }

    /// <summary>
    /// The stretch of this spine from <paramref name="from"/> to <paramref name="to"/>, clamped to its ends, as a spine of
    /// its own that starts at 0 there. It is resampled at the same <see cref="Spacing"/>.
    /// </summary>
    public HighwaySpine Slice(float from, float to)
    {
        var a = Math.Clamp(MathF.Min(from, to), 0, Length);
        var b = Math.Clamp(MathF.Max(from, to), 0, Length);
        if (b - a < Spacing * 1e-3f)
            b = MathF.Min(a + Spacing * 1e-3f, Length);
        if (b - a < Spacing * 1e-3f)
            a = MathF.Max(b - Spacing * 1e-3f, 0);

        var points = ImmutableArray.CreateBuilder<Vector2>();
        var distances = ImmutableArray.CreateBuilder<float>();
        for (var k = 0; ; k++)
        {
            var at = MathF.Min(a + k * Spacing, b);
            points.Add(PositionAt(at));
            distances.Add(at - a);
            if (at >= b)
                break;
        }

        if (points.Count > 2 && distances[^1] - distances[^2] < Spacing * 1e-3f)
        {
            points.RemoveAt(points.Count - 2);
            distances.RemoveAt(distances.Count - 2);
        }

        return new HighwaySpine(points.ToImmutable(), distances.ToImmutable(), Spacing);
    }

    /// <summary>The point at <paramref name="distance"/> along the spine, clamped to its ends.</summary>
    public Vector2 PositionAt(float distance)
    {
        var (index, t) = Locate(distance);
        return Vector2.Lerp(Points[index], Points[index + 1], t);
    }

    /// <summary>The unit direction the spine runs in at <paramref name="distance"/>, blended smoothly between samples.</summary>
    public Vector2 TangentAt(float distance)
    {
        var (index, t) = Locate(distance);
        var tangent = Vector2.Lerp(_tangents[index], _tangents[index + 1], t);
        return tangent.LengthSquared() > 1e-12f ? Vector2.Normalize(tangent) : _tangents[index];
    }

    /// <summary>The unit normal at <paramref name="distance"/>: the tangent turned to the far side of the road, screen up.</summary>
    public Vector2 NormalAt(float distance) => Normal(TangentAt(distance));

    /// <summary>The point at <paramref name="distance"/> along the spine and <paramref name="offset"/> to its side.</summary>
    public Vector2 PointAt(float distance, float offset) => PositionAt(distance) + NormalAt(distance) * offset;

    /// <summary>
    /// Where <paramref name="point"/> lies relative to the spine: the nearest place on it, and how far to its side.
    /// With a <paramref name="hint"/>, a recent distance of the same point, only the spine around it is searched.
    /// </summary>
    public SpinePoint Project(Vector2 point, float? hint = null)
    {
        int first = 0, last = Points.Length - 2;
        if (hint is { } near)
        {
            var (index, _) = Locate(near);
            first = Math.Max(index - ProjectionWindow, 0);
            last = Math.Min(index + ProjectionWindow, Points.Length - 2);
        }

        var best = float.MaxValue;
        var bestDistance = 0f;
        for (var i = first; i <= last; i++)
        {
            var a = Points[i];
            var ab = Points[i + 1] - a;
            var lengthSquared = ab.LengthSquared();
            var t = lengthSquared > 0 ? Math.Clamp(Vector2.Dot(point - a, ab) / lengthSquared, 0, 1) : 0;
            var squared = Vector2.DistanceSquared(point, a + ab * t);
            if (squared >= best)
                continue;
            best = squared;
            bestDistance = float.Lerp(Distances[i], Distances[i + 1], t);
        }

        var offset = Vector2.Dot(point - PositionAt(bestDistance), NormalAt(bestDistance));
        return new SpinePoint(bestDistance, offset);
    }

    /// <summary>The unit normal of a unit <paramref name="tangent"/>, turned to screen up: (x, z) → (z, −x).</summary>
    public static Vector2 Normal(Vector2 tangent) => new(tangent.Y, -tangent.X);

    private (int Index, float T) Locate(float distance)
    {
        var at = Math.Clamp(distance, 0, Length);
        var index = Math.Clamp((int)(at / Spacing), 0, Points.Length - 2);
        var span = Distances[index + 1] - Distances[index];
        var t = span > 0 ? Math.Clamp((at - Distances[index]) / span, 0, 1) : 0;
        return (index, t);
    }

    private static List<Vector2> Dense(IReadOnlyList<Vector2> controls)
    {
        Vector2 Control(int i) => i < 0
            ? 2 * controls[0] - controls[1]
            : i >= controls.Count
                ? 2 * controls[^1] - controls[^2]
                : controls[i];

        var dense = new List<Vector2>(controls.Count * DenseSteps) { controls[0] };
        for (var i = 0; i < controls.Count - 1; i++)
        {
            var (p0, p1, p2, p3) = (Control(i - 1), Control(i), Control(i + 1), Control(i + 2));
            for (var step = 1; step <= DenseSteps; step++)
                dense.Add(CatmullRom(p0, p1, p2, p3, step / (float)DenseSteps));
        }

        return dense;
    }

    private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
    {
        var t2 = t * t;
        var t3 = t2 * t;
        return 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
    }

    private static ImmutableArray<Vector2> Tangents(ImmutableArray<Vector2> points)
    {
        var tangents = ImmutableArray.CreateBuilder<Vector2>(points.Length);
        for (var i = 0; i < points.Length; i++)
        {
            var delta = points[Math.Min(i + 1, points.Length - 1)] - points[Math.Max(i - 1, 0)];
            tangents.Add(delta.LengthSquared() > 1e-12f ? Vector2.Normalize(delta) : Vector2.UnitX);
        }

        return tangents.MoveToImmutable();
    }
}
