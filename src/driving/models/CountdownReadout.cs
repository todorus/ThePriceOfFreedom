using System.Globalization;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// The time left on a drive as the countdown shows it, one part per unit, so each part can keep its own place on
/// screen: <c>16</c> minutes, <c>39</c> seconds and <c>873</c> milliseconds read as <c>16:39.873</c>.
/// </summary>
/// <param name="Minutes">The whole minutes, as many digits as they need, e.g. <c>16</c> or <c>0</c>.</param>
/// <param name="Seconds">The seconds within the minute, always two digits, e.g. <c>09</c>.</param>
/// <param name="Milliseconds">The milliseconds within the second, always three digits, e.g. <c>050</c>.</param>
public sealed record CountdownParts(string Minutes, string Seconds, string Milliseconds)
{
    /// <summary>The parts together, as <c>m:ss.mmm</c>.</summary>
    public string Text => $"{Minutes}:{Seconds}.{Milliseconds}";
}

/// <summary>
/// How the time left on a drive reads: minutes, seconds and milliseconds, as <c>16:39.873</c>. Minutes go as high as
/// they need to. The milliseconds are rounded up, so the readout only reaches <c>0:00.000</c> once the time has run out.
/// </summary>
public static class CountdownReadout
{
    /// <summary><paramref name="remaining"/> as minutes, seconds and milliseconds; a negative time reads as 0.</summary>
    public static CountdownParts Parts(TimeSpan remaining)
    {
        var ticks = Math.Max(remaining.Ticks, 0);
        var milliseconds = ticks / TimeSpan.TicksPerMillisecond + (ticks % TimeSpan.TicksPerMillisecond > 0 ? 1 : 0);
        var minutes = milliseconds / 60_000;
        var seconds = milliseconds / 1000 % 60;
        var rest = milliseconds % 1000;
        return new CountdownParts(
            minutes.ToString(CultureInfo.InvariantCulture),
            seconds.ToString("00", CultureInfo.InvariantCulture),
            rest.ToString("000", CultureInfo.InvariantCulture));
    }

    /// <summary><paramref name="remaining"/> as <c>m:ss.mmm</c>; a negative time reads as 0.</summary>
    public static string Text(TimeSpan remaining) => Parts(remaining).Text;
}
