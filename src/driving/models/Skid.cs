namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How hard the bike's rear tyre skids while the rider brakes: the brake, from 0 to 1, scaled by how fast the bike
/// goes. Below <see cref="StartSpeed"/> it does not skid; from there the skid builds up linearly until it is as strong
/// as the brake at <see cref="FullSpeed"/>, and stays there above it. Speeds are in km/h, the unit the window is
/// thought of in. It is presentation only: the skid sound and the burnout smoke follow it, the bike never feels it.
/// </summary>
public sealed record SkidSettings
{
    /// <summary>The speed, in km/h, where braking begins to skid.</summary>
    public float StartSpeed { get; init; } = 10f;

    /// <summary>The speed, in km/h, where the skid is as strong as the brake.</summary>
    public float FullSpeed { get; init; } = 250f;

    /// <summary>These settings with speeds never negative, and the full speed never below the start speed.</summary>
    public SkidSettings Sanitized()
    {
        var start = MathF.Max(StartSpeed, 0);
        return this with { StartSpeed = start, FullSpeed = MathF.Max(FullSpeed, start) };
    }

    /// <summary>
    /// How hard the tyre skids, from 0 to 1, at <paramref name="kilometresPerHour"/> with the rider's
    /// <paramref name="throttle"/>, from −1 (full brake) to 1 (full throttle). Only braking skids: the brake times how
    /// far into the window the speed is, from 0 at <see cref="StartSpeed"/> or below to 1 at <see cref="FullSpeed"/> or
    /// above, linear in between. A window with no width is a step at its start.
    /// </summary>
    public float Amount(float kilometresPerHour, float throttle)
    {
        var brake = Math.Clamp(-throttle, 0, 1);
        if (brake <= 0)
            return 0;

        var s = Sanitized();
        var width = s.FullSpeed - s.StartSpeed;
        var speed = width <= 0
            ? kilometresPerHour >= s.StartSpeed ? 1 : 0
            : Math.Clamp((kilometresPerHour - s.StartSpeed) / width, 0, 1);
        return brake * speed;
    }
}
