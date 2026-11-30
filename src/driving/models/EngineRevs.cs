namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How the bike's engine revs and shifts, for its sound only: nothing here changes how the bike drives. Engine speeds
/// are in revolutions per minute, road speeds in metres per second, times in seconds.
/// </summary>
public sealed record EngineSettings
{
    /// <summary>How far below <see cref="ShiftUpRpm"/> divided by one gear step <see cref="ShiftDownRpm"/> is kept, so
    /// the gears never hunt.</summary>
    private const float HuntMargin = 0.95f;

    private const float MinGearSpeed = 0.1f;

    /// <summary>The engine speed with the throttle shut and the clutch in; the start of the sound bank.</summary>
    public float IdleRpm { get; init; } = 1500f;

    /// <summary>The highest the engine revs; the end of the sound bank.</summary>
    public float RedlineRpm { get; init; } = 13000f;

    /// <summary>
    /// What the engine revs to at full throttle in first gear while the clutch slips, below the speed where the road
    /// would hold it under that.
    /// </summary>
    public float LaunchRpm { get; init; } = 7000f;

    /// <summary>How many gears the gearbox has.</summary>
    public int GearCount { get; init; } = 6;

    /// <summary>The road speed at the redline in first gear.</summary>
    public float FirstGearSpeed { get; init; } = 36f;

    /// <summary>The road speed at the redline in top gear. The gears in between are spaced evenly by ratio.</summary>
    public float TopGearSpeed { get; init; } = 100f;

    /// <summary>The engine speed at which the gearbox shifts up.</summary>
    public float ShiftUpRpm { get; init; } = 12000f;

    /// <summary>The engine speed below which the gearbox shifts down.</summary>
    public float ShiftDownRpm { get; init; } = 6500f;

    /// <summary>How long a shift takes: the throttle is cut while it lasts, and no other shift starts.</summary>
    public float ShiftTime { get; init; } = 0.12f;

    /// <summary>The fastest the engine speed climbs, in revolutions per minute per second.</summary>
    public float RevRise { get; init; } = 30000f;

    /// <summary>The fastest the engine speed falls, in revolutions per minute per second.</summary>
    public float RevFall { get; init; } = 20000f;

    /// <summary>
    /// How much faster the road goes at the redline in each gear than in the one below; 1 with a single gear.
    /// </summary>
    public float GearStep => GearCount <= 1 ? 1 : MathF.Pow(TopGearSpeed / FirstGearSpeed, 1f / (GearCount - 1));

    /// <summary>The road speed at the redline in <paramref name="gear"/>, counting from 1.</summary>
    public float GearSpeed(int gear) =>
        GearCount <= 1 ? TopGearSpeed : FirstGearSpeed * MathF.Pow(GearStep, Math.Clamp(gear, 1, GearCount) - 1);

    /// <summary>The engine speed the road turns it at, at <paramref name="speed"/> in <paramref name="gear"/>, with the clutch out.</summary>
    public float LockedRpm(float speed, int gear) => MathF.Max(speed, 0) / GearSpeed(gear) * RedlineRpm;

    /// <summary>These settings with every value in a range the engine can run with.</summary>
    public EngineSettings Sanitized()
    {
        var idle = MathF.Max(IdleRpm, 0);
        var redline = MathF.Max(RedlineRpm, idle + 1);
        var firstGearSpeed = MathF.Max(FirstGearSpeed, MinGearSpeed);
        var sanitized = this with
        {
            IdleRpm = idle,
            RedlineRpm = redline,
            LaunchRpm = Math.Clamp(LaunchRpm, idle, redline),
            GearCount = Math.Max(GearCount, 1),
            FirstGearSpeed = firstGearSpeed,
            TopGearSpeed = MathF.Max(TopGearSpeed, firstGearSpeed),
            ShiftUpRpm = Math.Clamp(ShiftUpRpm, idle, redline),
            ShiftTime = MathF.Max(ShiftTime, 0),
            RevRise = MathF.Max(RevRise, 0),
            RevFall = MathF.Max(RevFall, 0),
        };
        var huntFree = sanitized.ShiftUpRpm / sanitized.GearStep * HuntMargin;
        return sanitized with { ShiftDownRpm = Math.Clamp(ShiftDownRpm, 0, huntFree) };
    }
}

/// <summary>
/// The bike's engine, as heard: how fast it turns and which gear it is in. It follows the bike's speed and the rider's
/// throttle, shifting by itself, but the bike never feels it: it is there to drive the engine sound. With the clutch
/// out the road sets the engine speed; a shift cuts the throttle for <see cref="EngineSettings.ShiftTime"/> while the
/// engine speed drops to the higher gear or blips up to the lower one, and a sudden change, such as running into
/// traffic, is followed no faster than <see cref="EngineSettings.RevRise"/> and <see cref="EngineSettings.RevFall"/>.
/// </summary>
/// <param name="Rpm">How fast the engine turns; between idle and the redline.</param>
/// <param name="Gear">The gear it is in, counting from 1; during a shift, the gear it is shifting into.</param>
/// <param name="ShiftLeft">How long the shift under way still takes; 0 when none is.</param>
public sealed record EngineRevs(float Rpm, int Gear, float ShiftLeft)
{
    /// <summary>Whether a shift is under way.</summary>
    public bool Shifting => ShiftLeft > 0;

    /// <summary>
    /// The engine of a bike already going at <paramref name="speed"/>: in the lowest gear that keeps it under
    /// <see cref="EngineSettings.ShiftUpRpm"/>, or top gear, at the engine speed the road sets.
    /// </summary>
    public static EngineRevs Start(float speed, EngineSettings settings)
    {
        var s = settings.Sanitized();
        var gear = 1;
        while (gear < s.GearCount && s.LockedRpm(speed, gear) >= s.ShiftUpRpm)
            ++gear;
        return new EngineRevs(Math.Clamp(s.LockedRpm(speed, gear), s.IdleRpm, s.RedlineRpm), gear, 0);
    }

    /// <summary>
    /// The engine <paramref name="delta"/> seconds later, with the bike at <paramref name="speed"/> and the rider's
    /// <paramref name="throttle"/> (−1 full brake, 1 full throttle).
    /// </summary>
    public EngineRevs Step(float speed, float throttle, EngineSettings settings, float delta)
    {
        var dt = MathF.Max(delta, 0);
        if (dt == 0)
            return this;

        var s = settings.Sanitized();
        var gear = Math.Clamp(Gear, 1, s.GearCount);
        var shiftLeft = MathF.Max(ShiftLeft - dt, 0);
        if (shiftLeft == 0)
        {
            var locked = s.LockedRpm(speed, gear);
            if (gear < s.GearCount && locked >= s.ShiftUpRpm)
            {
                ++gear;
                shiftLeft = s.ShiftTime;
            }
            else if (gear > 1 && locked < s.ShiftDownRpm)
            {
                --gear;
                shiftLeft = s.ShiftTime;
            }
        }

        var target = s.LockedRpm(speed, gear);
        if (gear == 1 && shiftLeft == 0)
            target = MathF.Max(target, s.IdleRpm + Math.Clamp(throttle, 0, 1) * (s.LaunchRpm - s.IdleRpm));
        target = Math.Clamp(target, s.IdleRpm, s.RedlineRpm);

        var rpm = Math.Clamp(Rpm, s.IdleRpm, s.RedlineRpm);
        var difference = target - rpm;
        var step = (difference > 0 ? s.RevRise : s.RevFall) * dt;
        rpm = MathF.Abs(difference) <= step ? target : rpm + MathF.Sign(difference) * step;

        return new EngineRevs(rpm, gear, shiftLeft);
    }

    /// <summary>The engine speed between idle (0) and the redline (1): where in the sound bank it plays.</summary>
    public float Position(EngineSettings settings)
    {
        var s = settings.Sanitized();
        return Math.Clamp((Rpm - s.IdleRpm) / (s.RedlineRpm - s.IdleRpm), 0, 1);
    }

    /// <summary>
    /// How hard the engine pulls, from 0 to 1, with the rider's <paramref name="throttle"/>: none while shifting, braking
    /// or rolling, so those sound like the engine on the overrun.
    /// </summary>
    public float Load(float throttle) => Shifting ? 0 : Math.Clamp(throttle, 0, 1);
}
