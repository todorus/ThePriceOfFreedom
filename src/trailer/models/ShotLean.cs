using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Trailer.Models;

/// <summary>How the rider turns the bike on a shot's ride, which the bike's lean follows.</summary>
public enum ShotLeanMode
{
    /// <summary>As in the game: the rider turns as far as the ride turns off the road's direction.</summary>
    FromRide = 0,

    /// <summary>The rider eases into a set turn towards the end of the ride, whatever the ride does.</summary>
    Fixed = 1,

    /// <summary>The rider never turns, so the bike stays upright.</summary>
    Upright = 2,
}

/// <summary>How the rider turns the bike on a shot's ride.</summary>
public sealed record ShotLeanSettings
{
    /// <summary>Where the turn comes from.</summary>
    public ShotLeanMode Mode { get; init; } = ShotLeanMode.FromRide;

    /// <summary>
    /// The turn to hold at the hero point with <see cref="ShotLeanMode.Fixed"/>: from −1 (fully to the rider's right)
    /// to 1 (fully to their left).
    /// </summary>
    public float Turn { get; init; }

    /// <summary>
    /// How much more the rider turns than the ride does, with <see cref="ShotLeanMode.FromRide"/>: 1 as in the game,
    /// more to lean further into a gentle weave.
    /// </summary>
    public float Scale { get; init; } = 1f;

    /// <summary>The share of the ride, at its end, over which <see cref="ShotLeanMode.Fixed"/> eases into its turn.</summary>
    public float Blend { get; init; } = 0.3f;

    /// <summary>These settings with the turn between full right and full left, and a scale and blend never negative.</summary>
    public ShotLeanSettings Sanitized() => this with
    {
        Turn = Math.Clamp(float.IsFinite(Turn) ? Turn : 0, -1, 1),
        Scale = MathF.Max(float.IsFinite(Scale) ? Scale : 1, 0),
        Blend = Math.Clamp(float.IsFinite(Blend) ? Blend : 0, 0, 1),
    };
}

/// <summary>
/// How far the rider turns the bike at every step of a shot's ride, the way the game's bike reports it
/// (<see cref="Bike.Turn"/>): from −1 (fully to the rider's right) to 1 (fully to their left). The bike's lean follows
/// it in the scene, exactly as it does in the game.
/// </summary>
public static class ShotLean
{
    /// <summary>The turn at every one of <paramref name="poses"/>, on <paramref name="frame"/>.</summary>
    public static ImmutableList<float> Turns(
        IReadOnlyList<RidePose> poses, RoadFrame frame, BikeSettings bike, float speed, ShotLeanSettings settings)
    {
        var s = settings.Sanitized();
        return poses.Select(pose => s.Mode switch
        {
            ShotLeanMode.Upright => 0f,
            ShotLeanMode.Fixed => s.Turn * Ease(s.Blend <= 0 ? (pose.U >= 1 ? 1 : 0) : (pose.U - (1 - s.Blend)) / s.Blend),
            _ => Bike.Turn(new BikeState(speed, Steer(pose, frame) * s.Scale), frame.Direction, bike),
        }).ToImmutableList();
    }

    /// <summary>
    /// How far, in radians, the bike at <paramref name="pose"/> is turned off the direction of travel, towards the road's
    /// normal (screen up), the way <see cref="Bike.Heading"/> counts its steer.
    /// </summary>
    public static float Steer(RidePose pose, RoadFrame frame)
    {
        var forward = frame.Forward(pose.T);
        var normal = frame.Normal(pose.T);
        return MathF.Atan2(Vector2.Dot(pose.Heading, normal), Vector2.Dot(pose.Heading, forward));
    }

    /// <summary>
    /// The lean the game's bike settles on for <paramref name="turn"/> at <paramref name="speed"/> with its default lean
    /// settings, in radians, positive to the rider's left: what the editor shows before the scene runs.
    /// </summary>
    public static float PreviewAngle(float turn, float speed) => BikeLean.Target(turn, speed, new BikeLeanSettings());

    private static float Ease(float u)
    {
        var p = Math.Clamp(u, 0, 1);
        return p * p * (3 - 2 * p);
    }
}
