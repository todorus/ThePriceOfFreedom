using System.Globalization;

namespace InteractiveFiction.Driving.Models;

/// <summary>The units the remaining distance is shown in.</summary>
public enum DistanceUnit
{
    /// <summary>Kilometres, and metres for the last kilometre.</summary>
    Kilometres = 0,

    /// <summary>Miles, and feet for the last tenth of a mile.</summary>
    Miles = 1,
}

/// <summary>
/// How the distance left to the target reads. Every value is rounded up, so the readout only reaches 0 once the bike
/// has arrived.
/// </summary>
public static class DistanceReadout
{
    private const float MetresPerMile = 1609.344f;
    private const float MetresPerFoot = 0.3048f;

    /// <summary>
    /// <paramref name="metres"/> in <paramref name="unit"/>: <c>2.4 km</c> down to a kilometre and <c>850 m</c>, in
    /// tens of metres, below it; or <c>1.5 mi</c> down to a tenth of a mile and <c>500 ft</c>, in tens of feet, below
    /// it.
    /// </summary>
    public static string Text(float metres, DistanceUnit unit)
    {
        var left = float.IsFinite(metres) ? MathF.Max(metres, 0) : 0;
        return unit == DistanceUnit.Miles ? Imperial(left) : Metric(left);
    }

    private static string Metric(float metres)
    {
        return AtLeast(metres / 1000, 1)
            ? Format($"{Up(metres / 100) / 10:0.0} km")
            : Format($"{Up(metres / 10) * 10:0} m");
    }

    private static string Imperial(float metres)
    {
        return AtLeast(metres / MetresPerMile, 0.1)
            ? Format($"{Up(metres / MetresPerMile * 10) / 10:0.0} mi")
            : Format($"{Up(metres / MetresPerFoot / 10) * 10:0} ft");
    }

    private static bool AtLeast(double value, double threshold) => Math.Round(value, 4) >= threshold;

    // Rounded up, but forgiving the float error of a value that is a whole number.
    private static double Up(double value) => Math.Ceiling(Math.Round(value, 4));

    private static string Format(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
