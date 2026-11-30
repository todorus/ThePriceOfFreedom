using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Trailer.Models;

/// <summary>Where the bike is at one step of a shot's ride, which way it faces, and how far along the road it is.</summary>
/// <param name="Position">On the ground plane (X, Z).</param>
/// <param name="Heading">Its unit direction on the ground plane.</param>
/// <param name="T">How far into the road, the way the journey drives it: its path distance on the shot's road.</param>
/// <param name="U">How far along the ride, from 0 at its start to 1 at the hero point.</param>
public readonly record struct RidePose(Vector2 Position, Vector2 Heading, float T, float U);

/// <summary>How the bike rides up to the hero point. Lengths are in metres, the speed in metres per second.</summary>
public sealed record ShotRideSettings
{
    /// <summary>The lane the ride keeps to, before its weave: lane 0 is nearest screen down, as in the game.</summary>
    public int Lane { get; init; } = 1;

    /// <summary>How fast the bike rides.</summary>
    public float Speed { get; init; } = 300f / 3.6f;

    /// <summary>How far along the road the ride starts before the hero point.</summary>
    public float Length { get; init; } = 60f;

    /// <summary>
    /// How far, in metres, the ride is off its lane's middle at <c>u</c>, from 0 (where it starts) to 1 (the hero
    /// point); positive is to the rider's left. None to keep to the lane.
    /// </summary>
    public Func<float, float>? Weave { get; init; }

    /// <summary>These settings with a speed and a length the ride can be stepped along.</summary>
    public ShotRideSettings Sanitized() => this with
    {
        Lane = Math.Max(Lane, 0),
        Speed = MathF.Max(Speed, 0.1f),
        Length = MathF.Max(Length, 0),
    };
}

/// <summary>
/// The ride of a shot: the steps the bike takes, one every physics tick, from the start of its route to exactly the hero
/// point, at an even speed. Every step faces along the ride itself, so the bike turns into its weave.
/// </summary>
public static class ShotRide
{
    private const float Sample = 0.05f;

    /// <summary>
    /// The steps of <paramref name="settings"/>' ride on <paramref name="drive"/>, one every <paramref name="step"/>
    /// seconds, oldest first; the last one is at the hero point.
    /// </summary>
    public static ImmutableList<RidePose> Poses(ShotDrive drive, ShotRideSettings settings, float step)
    {
        var s = settings.Sanitized();
        var frame = drive.Frame;
        var layout = drive.Drive.Layout;
        var lane = drive.Section.LaneOffset(layout, Math.Min(s.Lane, drive.Section.Lanes - 1));
        var sign = frame.Direction.Sign();
        var startT = MathF.Max(drive.HeroT - s.Length, 0);
        var length = drive.HeroT - startT;

        Vector2 At(float t)
        {
            var u = length > 0 ? Math.Clamp((t - startT) / length, 0, 1) : 1;
            var weave = s.Weave?.Invoke(u) ?? 0;
            return frame.PointAt(t, lane + (float.IsFinite(weave) ? weave : 0) * sign);
        }

        // The ride's own length, so the steps are even along it rather than along the road.
        var count = Math.Max((int)MathF.Ceiling(length / Sample), 1);
        var ts = new float[count + 1];
        var arcs = new float[count + 1];
        var previous = At(startT);
        for (var i = 1; i <= count; i++)
        {
            ts[i] = startT + length * i / count;
            var point = At(ts[i]);
            arcs[i] = arcs[i - 1] + Vector2.Distance(previous, point);
            previous = point;
        }
        ts[0] = startT;

        var total = arcs[^1];
        var spacing = s.Speed * MathF.Max(step, 1e-4f);
        var steps = (int)MathF.Floor(total / spacing);
        var poses = ImmutableList.CreateBuilder<RidePose>();
        var segment = 1;
        for (var k = steps; k >= 0; k--)
        {
            var arc = total - k * spacing;
            while (segment < count && arcs[segment] < arc)
                segment++;
            var span = arcs[segment] - arcs[segment - 1];
            var f = span > 0 ? Math.Clamp((arc - arcs[segment - 1]) / span, 0, 1) : 1;
            var t = k == 0 ? drive.HeroT : ts[segment - 1] + (ts[segment] - ts[segment - 1]) * f;
            var position = At(t);
            var ahead = At(MathF.Min(t + Sample, drive.HeroT)) - At(MathF.Max(t - Sample, startT));
            var heading = ahead.LengthSquared() > 1e-10f ? Vector2.Normalize(ahead) : frame.Forward(t);
            var u = length > 0 ? (t - startT) / length : 1;
            poses.Add(new RidePose(position, heading, t, u));
        }

        return poses.ToImmutable();
    }
}
