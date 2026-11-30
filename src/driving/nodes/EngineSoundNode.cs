#nullable enable

using System;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The sound of the player's bike's engine. It follows the bike's speed and the rider's throttle with its own
/// <see cref="EngineRevs"/>, which revs and shifts by itself, and hands the engine sound what it needs every physics
/// tick with <see cref="LiveInputsChangedEventHandler"/>. It is sound only: the bike never feels it, and tuning it never
/// changes how the bike drives. The engine is started, with <see cref="StartedEventHandler"/>, once the bike's first
/// speed arrives. It hands the bike's skid on to the engine sound with <see cref="SkidChangedEventHandler"/>, which plays
/// the skid sound.
/// </summary>
/// <remarks>
/// <c>scenes/engine_sound.tscn</c> is this node with a <c>BungeeEngineAudio</c> wired up. Connect the bike's
/// <c>SpeedChanged</c> to <see cref="OnBikeSpeedChanged"/> and its <c>ThrottleChanged</c> to
/// <see cref="OnBikeThrottleChanged"/>, and the skid's <c>SkidChanged</c> to <see cref="OnSkidChanged"/>; the
/// connections may be deferred. Its <c>Audio</c> runs <c>bike_engine_audio.gd</c>, which takes the skid.
/// </remarks>
[GlobalClass]
public partial class EngineSoundNode : Node
{
    private static readonly EngineSettings Defaults = new();

    private EngineRevs? _revs;
    private float _speed;
    private float _throttle;

    /// <summary>
    /// What the engine sounds like now: where it revs between idle (0) and the redline (1), how hard it pulls (0 to 1),
    /// the bike's speed in km/h, the gear, counting from 1, and whether it is shifting. Connect it to the
    /// <c>BungeeEngineAudio</c>'s <c>update_live_inputs</c>, which plays the shift sounds itself when the gear changes.
    /// </summary>
    [Signal]
    public delegate void LiveInputsChangedEventHandler(float rpmPosition, float throttle, float speedKmh, int gear, bool isShifting);

    /// <summary>The ride has begun, so the engine runs. Connect it to the <c>BungeeEngineAudio</c>'s <c>start_engine</c>.</summary>
    [Signal] public delegate void StartedEventHandler();

    /// <summary>
    /// How hard the bike's rear tyre skids, from 0 to 1. Connect it to the <c>BikeEngineAudio</c>'s
    /// <c>update_skid</c>.
    /// </summary>
    [Signal] public delegate void SkidChangedEventHandler(float amount);

    /// <summary>The engine speed with the throttle shut; where the sound bank starts.</summary>
    [ExportGroup("Revs")]
    [Export(PropertyHint.Range, "0,20000,50,or_greater,suffix:rpm")]
    public float IdleRpm { get; set; } = Defaults.IdleRpm;

    /// <summary>The highest the engine revs; where the sound bank ends.</summary>
    [Export(PropertyHint.Range, "0,20000,50,or_greater,suffix:rpm")]
    public float RedlineRpm { get; set; } = Defaults.RedlineRpm;

    /// <summary>What the engine revs to at full throttle in first gear while the clutch slips, near a standstill.</summary>
    [Export(PropertyHint.Range, "0,20000,50,or_greater,suffix:rpm")]
    public float LaunchRpm { get; set; } = Defaults.LaunchRpm;

    /// <summary>The fastest the engine speed climbs, as after a shift down.</summary>
    [Export(PropertyHint.Range, "0,100000,500,or_greater,suffix:rpm/s")]
    public float RevRise { get; set; } = Defaults.RevRise;

    /// <summary>The fastest the engine speed falls, as after a shift up or running into traffic.</summary>
    [Export(PropertyHint.Range, "0,100000,500,or_greater,suffix:rpm/s")]
    public float RevFall { get; set; } = Defaults.RevFall;

    /// <summary>How many gears the gearbox has. The engine sound plays shifts for up to 6.</summary>
    [ExportGroup("Gears")]
    [Export(PropertyHint.Range, "1,6,1")]
    public int GearCount { get; set; } = Defaults.GearCount;

    /// <summary>The bike's speed at the redline in first gear.</summary>
    [Export(PropertyHint.Range, "1,400,1,or_greater,suffix:km/h")]
    public float FirstGearSpeed { get; set; } = KilometresPerHour(Defaults.FirstGearSpeed);

    /// <summary>The bike's speed at the redline in top gear; the gears in between are spaced evenly by ratio.</summary>
    [Export(PropertyHint.Range, "1,400,1,or_greater,suffix:km/h")]
    public float TopGearSpeed { get; set; } = KilometresPerHour(Defaults.TopGearSpeed);

    /// <summary>The engine speed at which the gearbox shifts up.</summary>
    [ExportGroup("Shifting")]
    [Export(PropertyHint.Range, "0,20000,50,or_greater,suffix:rpm")]
    public float ShiftUpRpm { get; set; } = Defaults.ShiftUpRpm;

    /// <summary>
    /// The engine speed below which the gearbox shifts down; kept a gear step under <see cref="ShiftUpRpm"/>, so the
    /// gears never hunt.
    /// </summary>
    [Export(PropertyHint.Range, "0,20000,50,or_greater,suffix:rpm")]
    public float ShiftDownRpm { get; set; } = Defaults.ShiftDownRpm;

    /// <summary>How long a shift takes, with the throttle cut.</summary>
    [Export(PropertyHint.Range, "0,1,0.01,or_greater,suffix:s")]
    public float ShiftTime { get; set; } = Defaults.ShiftTime;

    /// <summary>The settings these exports describe.</summary>
    public EngineSettings Settings => new()
    {
        IdleRpm = IdleRpm,
        RedlineRpm = RedlineRpm,
        LaunchRpm = LaunchRpm,
        RevRise = RevRise,
        RevFall = RevFall,
        GearCount = GearCount,
        FirstGearSpeed = MetresPerSecond(FirstGearSpeed),
        TopGearSpeed = MetresPerSecond(TopGearSpeed),
        ShiftUpRpm = ShiftUpRpm,
        ShiftDownRpm = ShiftDownRpm,
        ShiftTime = ShiftTime,
    };

    /// <summary>The bike's speed, in metres per second. Connect the bike's <c>SpeedChanged</c> here.</summary>
    public void OnBikeSpeedChanged(float speed)
    {
        _speed = speed;
        if (_revs is not null)
            return;

        var settings = Settings;
        EmitSignal(SignalName.Started);
        Hand(EngineRevs.Start(speed, settings), settings);
    }

    /// <summary>
    /// How hard the rider asks the bike to go, from −1 (full brake) to 1 (full throttle). Connect the bike's
    /// <c>ThrottleChanged</c> here.
    /// </summary>
    public void OnBikeThrottleChanged(float throttle) => _throttle = throttle;

    /// <summary>How hard the bike's rear tyre skids, from 0 to 1. Connect the skid's <c>SkidChanged</c> here.</summary>
    public void OnSkidChanged(float amount) => EmitSignal(SignalName.SkidChanged, amount);

    public override void _PhysicsProcess(double delta)
    {
        if (_revs is not { } revs)
            return;

        var settings = Settings;
        Hand(revs.Step(_speed, _throttle, settings, (float)delta), settings);
    }

    private void Hand(EngineRevs revs, EngineSettings settings)
    {
        _revs = revs;
        EmitSignal(
            SignalName.LiveInputsChanged,
            revs.Position(settings),
            revs.Load(_throttle),
            KilometresPerHour(MathF.Max(_speed, 0)),
            revs.Gear,
            revs.Shifting);
    }

    private static float KilometresPerHour(float metresPerSecond) =>
        SpeedUnit.KilometresPerHour.FromMetresPerSecond(metresPerSecond);

    private static float MetresPerSecond(float kilometresPerHour) =>
        kilometresPerHour / SpeedUnit.KilometresPerHour.FromMetresPerSecond(1);
}
