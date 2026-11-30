namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How much the driving view blurs with the bike's speed. Below <see cref="StartSpeed"/> it is sharp; from there the
/// blur builds up linearly until it is at <see cref="MaxStrength"/> at <see cref="FullSpeed"/>, and stays there above
/// it. Speeds are in km/h, the unit the window is thought of in. The blur does not follow the bike's speed directly but
/// a <see cref="SpeedReadout"/> of it that changes no faster than <see cref="SlewRate"/>, so a sudden drop, such as
/// running into traffic, fades the blur out instead of cutting it.
/// </summary>
public sealed record MotionBlurSettings
{
    /// <summary>The speed, in km/h, where the blur begins.</summary>
    public float StartSpeed { get; init; } = 150f;

    /// <summary>The speed, in km/h, where the blur reaches <see cref="MaxStrength"/>.</summary>
    public float FullSpeed { get; init; } = 350f;

    /// <summary>How long the streak is at full blur, as a share of the screen's width.</summary>
    public float MaxStrength { get; init; } = 0.03f;

    /// <summary>
    /// The fastest the speed the blur follows changes, in metres per second squared; the speedometer's by default, so
    /// ordinary riding is followed as it happens and only a sudden change is eased.
    /// </summary>
    public float SlewRate { get; init; } = new SpeedometerSettings().SlewRate;

    /// <summary>How the speed the blur follows moves towards the bike's: at <see cref="SlewRate"/>.</summary>
    public SpeedometerSettings Follow => new() { SlewRate = SlewRate };

    /// <summary>
    /// These settings with every value in a range the blur can work with: speeds never negative, the full speed never
    /// below the start speed, the strength between 0 and 1, and the slew rate never negative.
    /// </summary>
    public MotionBlurSettings Sanitized()
    {
        var start = MathF.Max(StartSpeed, 0);
        return this with
        {
            StartSpeed = start,
            FullSpeed = MathF.Max(FullSpeed, start),
            MaxStrength = Math.Clamp(MaxStrength, 0, 1),
            SlewRate = MathF.Max(SlewRate, 0),
        };
    }

    /// <summary>
    /// How far into the window <paramref name="kilometresPerHour"/> is, from 0 at <see cref="StartSpeed"/> or below to
    /// 1 at <see cref="FullSpeed"/> or above, linear in between. A window with no width is a step at its start.
    /// </summary>
    public float Amount(float kilometresPerHour)
    {
        var s = Sanitized();
        var width = s.FullSpeed - s.StartSpeed;
        if (width <= 0)
            return kilometresPerHour >= s.StartSpeed ? 1 : 0;
        return Math.Clamp((kilometresPerHour - s.StartSpeed) / width, 0, 1);
    }

    /// <summary>How long the streak is at <paramref name="kilometresPerHour"/>, as a share of the screen's width.</summary>
    public float Strength(float kilometresPerHour) => Amount(kilometresPerHour) * Sanitized().MaxStrength;
}
