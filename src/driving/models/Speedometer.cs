using System.Globalization;

namespace InteractiveFiction.Driving.Models;

/// <summary>The unit the speedometer shows the bike's speed in.</summary>
public enum SpeedUnit
{
    KilometresPerHour = 0,
    MilesPerHour = 1,
}

public static class SpeedUnitExtensions
{
    private const float KilometresPerHourPerMetrePerSecond = 3.6f;
    private const float MilesPerHourPerMetrePerSecond = 3600f / 1609.344f;

    /// <summary><paramref name="metresPerSecond"/> in this unit.</summary>
    public static float FromMetresPerSecond(this SpeedUnit unit, float metresPerSecond) => unit switch
    {
        SpeedUnit.MilesPerHour => metresPerSecond * MilesPerHourPerMetrePerSecond,
        _ => metresPerSecond * KilometresPerHourPerMetrePerSecond,
    };

    /// <summary>What follows the number on the speedometer: <c>km/h</c> or <c>mph</c>.</summary>
    public static string Suffix(this SpeedUnit unit) => unit == SpeedUnit.MilesPerHour ? "mph" : "km/h";
}

/// <summary>How the speedometer follows the bike's speed.</summary>
public sealed record SpeedometerSettings
{
    /// <summary>
    /// The fastest the shown speed changes, in metres per second squared. Above the bike's own acceleration and braking,
    /// so ordinary riding is shown as it happens, and only a sudden change, such as running into traffic, is seen
    /// falling or climbing to its new value.
    /// </summary>
    public float SlewRate { get; init; } = 60f;

    /// <summary>These settings with every value in a range the speedometer can show.</summary>
    public SpeedometerSettings Sanitized() => this with { SlewRate = MathF.Max(SlewRate, 0) };
}

/// <summary>
/// The speed the speedometer shows, in metres per second. It follows the bike's actual speed, but never changes faster
/// than <see cref="SpeedometerSettings.SlewRate"/>, so a sudden drop is seen plummeting to its new value rather than
/// snapping to it.
/// </summary>
/// <param name="Shown">The speed shown; never negative.</param>
public sealed record SpeedReadout(float Shown)
{
    /// <summary>A readout that shows <paramref name="actual"/> straight away, as when a drive starts.</summary>
    public static SpeedReadout Start(float actual) => new(MathF.Max(actual, 0));

    /// <summary>The readout <paramref name="delta"/> seconds later, moved towards <paramref name="actual"/>.</summary>
    public SpeedReadout Step(float actual, float delta, SpeedometerSettings settings)
    {
        var target = MathF.Max(actual, 0);
        var step = settings.Sanitized().SlewRate * MathF.Max(delta, 0);
        var difference = target - Shown;
        return MathF.Abs(difference) <= step ? new(target) : new(Shown + MathF.Sign(difference) * step);
    }

    /// <summary>
    /// The shown speed in <paramref name="unit"/>, to the nearest whole number, without its unit, e.g. <c>128</c>; the
    /// speedometer shows <see cref="SpeedUnitExtensions.Suffix"/> beside it.
    /// </summary>
    public string Value(SpeedUnit unit)
    {
        var value = MathF.Round(unit.FromMetresPerSecond(Shown), MidpointRounding.AwayFromZero);
        return string.Create(CultureInfo.InvariantCulture, $"{value:0}");
    }
}
