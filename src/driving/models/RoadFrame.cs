using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// An offset that stays at <see cref="From"/> up to <see cref="Start"/>, eases (smoothstep) to <see cref="To"/> by
/// <see cref="End"/>, and stays there. It is how the edges, walls and lines of a road move apart or together where the
/// road splits, merges or widens.
/// </summary>
public readonly record struct Taper(float From, float To, float Start, float End)
{
    /// <summary>An offset that never changes.</summary>
    public static Taper Constant(float value) => new(value, value, 0, 0);

    /// <summary>Whether it never changes.</summary>
    public bool IsConstant => From == To;

    /// <summary>The offset at <paramref name="t"/>.</summary>
    public float At(float t)
    {
        if (IsConstant)
            return From;
        var span = End - Start;
        var u = span > 0 ? Math.Clamp((t - Start) / span, 0, 1) : t >= End ? 1 : 0;
        return From + (To - From) * Smooth(u);
    }

    public static Taper operator +(Taper taper, float shift) => taper with { From = taper.From + shift, To = taper.To + shift };

    public static Taper operator -(Taper taper, float shift) => taper + -shift;

    public static Taper operator *(Taper taper, float scale) => taper with { From = taper.From * scale, To = taper.To * scale };

    public static Taper operator -(Taper taper) => taper * -1;

    /// <summary>Smoothstep: 0 at 0, 1 at 1, level at both ends.</summary>
    public static float Smooth(float u)
    {
        var p = Math.Clamp(u, 0, 1);
        return p * p * (3 - 2 * p);
    }

    /// <summary>Where in [0, 1] <see cref="Smooth"/> reaches <paramref name="value"/>.</summary>
    public static float InverseSmooth(float value)
    {
        var target = Math.Clamp(value, 0, 1);
        float low = 0, high = 1;
        for (var i = 0; i < 40; i++)
        {
            var mid = (low + high) / 2;
            if (Smooth(mid) < target)
                low = mid;
            else
                high = mid;
        }

        return (low + high) / 2;
    }
}

/// <summary>
/// A road's spine seen the way the journey drives it. A <see cref="HighwaySpine"/> always runs towards screen right; a
/// frame counts <em>t</em> from the end the journey enters, so a journey to screen left counts from the spine's end.
/// Offsets are the spine's own: positive is screen up, whichever way the journey runs.
/// </summary>
public sealed record RoadFrame(HighwaySpine Spine, TravelDirection Direction)
{
    /// <summary>How long the road is.</summary>
    public float Length => Spine.Length;

    /// <summary>The distance along the spine of <paramref name="t"/> into the road.</summary>
    public float SpineDistance(float t) => Direction == TravelDirection.Left ? Length - t : t;

    /// <summary>How far into the road, in the direction of travel, <paramref name="spineDistance"/> along its spine is.</summary>
    public float T(float spineDistance) => Direction == TravelDirection.Left ? Length - spineDistance : spineDistance;

    /// <summary>The point <paramref name="t"/> into the road and <paramref name="offset"/> to its side.</summary>
    public Vector2 PointAt(float t, float offset) => Spine.PointAt(SpineDistance(t), offset);

    /// <summary>The unit direction of travel at <paramref name="t"/>.</summary>
    public Vector2 Forward(float t) => Spine.TangentAt(SpineDistance(t)) * Direction.Sign();

    /// <summary>The unit normal at <paramref name="t"/>: screen up.</summary>
    public Vector2 Normal(float t) => Spine.NormalAt(SpineDistance(t));

    /// <summary>The direction of travel at <paramref name="t"/>, as an angle on (X, Z).</summary>
    public float Heading(float t)
    {
        var forward = Forward(t);
        return MathF.Atan2(forward.Y, forward.X);
    }

    /// <summary>Where <paramref name="point"/> lies on this road: how far into it, and how far to its side.</summary>
    public SpinePoint Project(Vector2 point, float? hint = null)
    {
        var projected = Spine.Project(point, hint is { } t ? SpineDistance(t) : null);
        return projected with { Distance = T(projected.Distance) };
    }

    /// <summary>
    /// The road through <paramref name="points"/>, given in the order the journey drives them, sampled every
    /// <paramref name="spacing"/>, and cut to <paramref name="length"/> from the end the journey enters.
    /// </summary>
    /// <param name="entry">
    /// The direction of travel the road enters with, when it carries on from another road: it runs in exactly that way,
    /// so the two meet without a crack.
    /// </param>
    public static RoadFrame Through(
        IReadOnlyList<Vector2> points, TravelDirection direction, float spacing, float? length = null, Vector2? entry = null)
    {
        var frame = Build(points, direction, spacing, length);
        if (entry is not { } forward)
            return frame;
        var spine = direction == TravelDirection.Left ? frame.Spine.WithEnds(end: -forward) : frame.Spine.WithEnds(start: forward);
        return frame with { Spine = spine };
    }

    private static RoadFrame Build(IReadOnlyList<Vector2> points, TravelDirection direction, float spacing, float? length)
    {
        if (direction == TravelDirection.Right)
            return new RoadFrame(HighwaySpine.Through(points, spacing, length), direction);

        var spine = HighwaySpine.Through(points.Reverse().ToList(), spacing);
        if (length is { } wanted && wanted < spine.Length)
        {
            var cut = MathF.Max(wanted, 0);
            spine = spine.Slice(spine.Length - cut, spine.Length);
        }

        return new RoadFrame(spine, direction);
    }
}
