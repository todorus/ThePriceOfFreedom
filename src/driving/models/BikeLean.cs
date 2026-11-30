namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How far the bike's body leans into a turn. Angles are in radians, speeds in km/h (the unit the window is thought of
/// in), the rate in radians per second. It is presentation only: the bike's collision shape never leans.
/// </summary>
public sealed record BikeLeanSettings
{
    /// <summary>How far the bike leans when turning fully at <see cref="FullSpeed"/> or faster: 25°.</summary>
    public float MaxAngle { get; init; } = 25f * MathF.PI / 180f;

    /// <summary>The speed, in km/h, below which the bike does not lean at all.</summary>
    public float StartSpeed { get; init; } = 20f;

    /// <summary>The speed, in km/h, from which a full turn leans the bike by <see cref="MaxAngle"/>.</summary>
    public float FullSpeed { get; init; } = 200f;

    /// <summary>How quickly the lean follows the turn and the speed: 120° per second.</summary>
    public float Rate { get; init; } = 120f * MathF.PI / 180f;

    /// <summary>
    /// These settings with the angle between upright and lying flat, speeds never negative, the full speed never below
    /// the start speed, and the rate never negative.
    /// </summary>
    public BikeLeanSettings Sanitized()
    {
        var start = MathF.Max(StartSpeed, 0);
        return this with
        {
            MaxAngle = Math.Clamp(MaxAngle, 0, MathF.PI / 2),
            StartSpeed = start,
            FullSpeed = MathF.Max(FullSpeed, start),
            Rate = MathF.Max(Rate, 0),
        };
    }
}

/// <summary>
/// The bike's lean into a turn. The rider leans the way they turn, and the faster they go, the further: at a crawl the
/// bike stays upright, at speed a full turn lays it over by <see cref="BikeLeanSettings.MaxAngle"/>. Positive leans to
/// the rider's left, as <see cref="Bike.Turn"/> turns to it.
/// </summary>
public static class BikeLean
{
    /// <summary>
    /// The lean the bike settles on while the rider <paramref name="turn"/>s (−1 fully right to 1 fully left) at
    /// <paramref name="metresPerSecond"/>: the turn times <see cref="BikeLeanSettings.MaxAngle"/>, times how far into the
    /// speed window it goes, from 0 at <see cref="BikeLeanSettings.StartSpeed"/> or below to 1 at
    /// <see cref="BikeLeanSettings.FullSpeed"/> or above, linear in between. A window with no width is a step at its
    /// start.
    /// </summary>
    public static float Target(float turn, float metresPerSecond, BikeLeanSettings settings)
    {
        var s = settings.Sanitized();
        var speed = SpeedUnit.KilometresPerHour.FromMetresPerSecond(metresPerSecond);
        var width = s.FullSpeed - s.StartSpeed;
        var factor = width <= 0
            ? speed >= s.StartSpeed ? 1 : 0
            : Math.Clamp((speed - s.StartSpeed) / width, 0, 1);
        return s.MaxAngle * Math.Clamp(turn, -1, 1) * factor;
    }

    /// <summary>
    /// The lean <paramref name="delta"/> seconds after <paramref name="current"/>: moved towards
    /// <paramref name="target"/> at <see cref="BikeLeanSettings.Rate"/>, never past it.
    /// </summary>
    public static float Step(float current, float target, BikeLeanSettings settings, float delta)
    {
        var step = settings.Sanitized().Rate * MathF.Max(delta, 0);
        return MathF.Abs(target - current) <= step ? target : current + MathF.Sign(target - current) * step;
    }
}
