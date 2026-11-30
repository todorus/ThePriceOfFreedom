using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// Lays out a weaving highway that runs towards screen right. Every <see cref="SpineSettings.ControlSpacing"/> the
/// road picks a new heading within <see cref="SpineSettings.MaxDrift"/> of screen right and turns towards it by at most
/// <see cref="SpineSettings.MaxBend"/>; a smooth curve through those control points is the spine. The same settings
/// always give the same spine.
/// </summary>
/// <remarks>Later, the control points come from the route on the city map instead of the seed.</remarks>
public static class SpineGenerator
{
    /// <summary>The spine these settings describe, starting at the origin, heading towards +X.</summary>
    public static HighwaySpine Generate(SpineSettings settings)
    {
        var s = settings.Sanitized();
        var random = new Random(s.Seed);

        // Two spare control points, so the curve is long enough to cut off at the exact length.
        var count = (int)MathF.Ceiling(s.Length / s.ControlSpacing) + 2;
        var points = new List<Vector2>(count + 1) { Vector2.Zero };
        var position = Vector2.Zero;
        var heading = 0f;
        for (var i = 0; i < count; i++)
        {
            var target = (float)(random.NextDouble() * 2 - 1) * s.MaxDrift;
            heading = Math.Clamp(heading + Math.Clamp(target - heading, -s.MaxBend, s.MaxBend), -s.MaxDrift, s.MaxDrift);
            position += new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * s.ControlSpacing;
            points.Add(position);
        }

        return HighwaySpine.Through(points, s.SampleSpacing, s.Length);
    }

    /// <summary>
    /// The control points of a road that carries on from <paramref name="start"/>, heading <paramref name="heading"/>
    /// (radians, as (cos, sin) on (X, Z)), for at least <paramref name="length"/>, in the order it is driven. The first
    /// step runs straight on along <paramref name="heading"/>, so a curve through them leaves <paramref name="start"/>
    /// the way the road before it arrived. After that, every <see cref="SpineSettings.ControlSpacing"/> it turns by at
    /// most <see cref="SpineSettings.MaxBend"/> towards a new heading within <see cref="SpineSettings.MaxDrift"/> of
    /// <paramref name="course"/>: 0 for a journey to screen right, π for one to screen left. A road that starts further
    /// off its course than that turns back towards it. The same arguments always give the same points.
    /// </summary>
    public static IReadOnlyList<Vector2> Continue(
        Vector2 start, float heading, float course, float length, SpineSettings settings, int seed)
    {
        var s = settings.Sanitized();
        var random = new Random(seed);

        // Two spare control points, so the curve is long enough to cut off at the exact length.
        var count = (int)MathF.Ceiling(MathF.Max(length, 0) / s.ControlSpacing) + 2;
        var points = new List<Vector2>(count + 2) { start };
        var position = start + new Vector2(MathF.Cos(heading), MathF.Sin(heading)) * s.ControlSpacing;
        points.Add(position);
        var current = heading;
        for (var i = 0; i < count; i++)
        {
            var target = course + (float)(random.NextDouble() * 2 - 1) * s.MaxDrift;
            current += Math.Clamp(Angle(target - current), -s.MaxBend, s.MaxBend);
            position += new Vector2(MathF.Cos(current), MathF.Sin(current)) * s.ControlSpacing;
            points.Add(position);
        }

        return points;
    }

    /// <summary>An angle turned into (−π, π].</summary>
    private static float Angle(float angle)
    {
        var a = MathF.IEEERemainder(angle, 2 * MathF.PI);
        return a <= -MathF.PI ? a + 2 * MathF.PI : a;
    }
}
