#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Blurs the driving view with the bike's speed. Below <see cref="StartSpeed"/> the view is sharp; from there the blur
/// builds up linearly until it is at <see cref="MaxStrength"/> at <see cref="FullSpeed"/>, and stays there above it
/// (<see cref="MotionBlurSettings"/>). Like the speedometer, it follows the bike's speed with a
/// <see cref="SpeedReadout"/>, so ordinary riding is followed as it happens, while a sudden change, such as running into
/// traffic, eases the blur at <see cref="SlewRate"/> instead of snapping it. It hands the streak's length to its screen
/// with <see cref="StrengthChangedEventHandler"/>, whenever it changes.
/// </summary>
/// <remarks>
/// <c>scenes/motion_blur.tscn</c> is this node with its full-screen <see cref="MotionBlurScreenNode"/> and its
/// <see cref="MotionBlurMaskNode"/>, which keeps the player sharp, wired up, on a layer below the speedometer's, so the
/// HUD stays sharp. Connect the bike's <c>SpeedChanged</c> to
/// <see cref="OnBikeSpeedChanged"/> and the camera's <c>Framed</c> to <see cref="OnCameraFramed"/>; the connections may
/// be deferred.
/// </remarks>
[GlobalClass]
public partial class MotionBlurNode : CanvasLayer
{
    private static readonly MotionBlurSettings Defaults = new();

    private SpeedReadout? _readout;
    private float _actual;
    private float? _strength;
    private Vector2? _flow;

    /// <summary>
    /// How the driving camera frames the road, and how big the screen is. Connect it to the mask's <c>OnFramed</c>.
    /// </summary>
    [Signal] public delegate void MaskFramedEventHandler(Transform3D transform, float fieldOfView, Vector2I screenSize);

    /// <summary>
    /// How long the streak is, as a share of the screen's width; 0 is sharp. Connect it to the screen's
    /// <c>OnStrengthChanged</c>.
    /// </summary>
    [Signal] public delegate void StrengthChangedEventHandler(float strength);

    /// <summary>
    /// The direction, on screen, the world moves in; the streak trails behind it. Connect it to the screen's
    /// <c>OnFlowChanged</c>.
    /// </summary>
    [Signal] public delegate void FlowChangedEventHandler(Vector2 flow);

    /// <summary>The speed where the blur begins.</summary>
    [ExportGroup("Speed window")]
    [Export(PropertyHint.Range, "0,400,1,or_greater,suffix:km/h")]
    public float StartSpeed { get; set; } = Defaults.StartSpeed;

    /// <summary>The speed where the blur reaches <see cref="MaxStrength"/>.</summary>
    [Export(PropertyHint.Range, "0,400,1,or_greater,suffix:km/h")]
    public float FullSpeed { get; set; } = Defaults.FullSpeed;

    /// <summary>How long the streak is at full blur, as a share of the screen's width.</summary>
    [ExportGroup("Blur")]
    [Export(PropertyHint.Range, "0,0.2,0.001,or_greater")]
    public float MaxStrength { get; set; } = Defaults.MaxStrength;

    /// <summary>
    /// The fastest the speed the blur follows changes; the speedometer's by default, so only sudden changes are eased.
    /// </summary>
    [ExportGroup("Easing")]
    [Export(PropertyHint.Range, "1,500,1,or_greater,suffix:m/s²")]
    public float SlewRate { get; set; } = Defaults.SlewRate;

    /// <summary>The settings these exports describe.</summary>
    public MotionBlurSettings Settings => new()
    {
        StartSpeed = StartSpeed,
        FullSpeed = FullSpeed,
        MaxStrength = MaxStrength,
        SlewRate = SlewRate,
    };

    /// <summary>The bike's speed, in metres per second. Connect the bike's <c>SpeedChanged</c> here.</summary>
    public void OnBikeSpeedChanged(float speed)
    {
        _actual = speed;
        if (_readout is null)
            Show(SpeedReadout.Start(speed), Settings);
    }

    /// <summary>How the driving camera frames the road. Connect the camera's <c>Framed</c> here.</summary>
    public void OnCameraFramed(Transform3D transform, float fieldOfView, Vector2 flow)
    {
        EmitSignal(SignalName.MaskFramed, transform, fieldOfView, ScreenSize());
        if (flow == _flow)
            return;
        _flow = flow;
        EmitSignal(SignalName.FlowChanged, flow);
    }

    /// <summary>
    /// The size, in pixels, the view is drawn at. With the project's <c>canvas_items</c> stretch this is the window's
    /// real size, not the base size its visible rect is measured in.
    /// </summary>
    public Vector2I ScreenSize()
    {
        var viewport = GetViewport();
        var size = viewport switch
        {
            Window window => window.Size,
            SubViewport sub => sub.Size,
            _ => Vector2I.Zero,
        };
        if (size.X > 0 && size.Y > 0)
            return size;
        var visible = viewport.GetVisibleRect().Size;
        return new Vector2I((int)visible.X, (int)visible.Y);
    }

    public override void _Process(double delta)
    {
        if (_readout is not { } readout)
            return;
        var settings = Settings;
        Show(readout.Step(_actual, (float)delta, settings.Follow), settings);
    }

    private void Show(SpeedReadout readout, MotionBlurSettings settings)
    {
        _readout = readout;
        var strength = settings.Strength(SpeedUnit.KilometresPerHour.FromMetresPerSecond(readout.Shown));
        if (strength == _strength)
            return;
        _strength = strength;
        EmitSignal(SignalName.StrengthChanged, strength);
    }
}
