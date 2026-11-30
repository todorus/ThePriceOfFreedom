#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Shows how fast the bike goes, in <see cref="Unit"/>. It follows the bike's speed with a <see cref="SpeedReadout"/>,
/// so ordinary riding is shown as it happens, while a sudden change, such as running into traffic, is seen plummeting
/// or climbing to its new value at <see cref="SlewRate"/> instead of snapping. It hands the number to show to its
/// label with <see cref="ValueChangedEventHandler"/>, whenever the number changes, and the unit to its own label with
/// <see cref="UnitChangedEventHandler"/>, so the unit keeps its place while the number changes.
/// </summary>
/// <remarks>
/// <c>scenes/speedometer.tscn</c> is this node with its number and unit in the bottom-left corner, wired up. Connect
/// the bike's <c>SpeedChanged</c> to <see cref="OnBikeSpeedChanged"/>, and the driving root's <c>MirroredChanged</c> to
/// <see cref="OnMirroredChanged"/>, which moves it to the bottom-right corner on a drive to screen left; both
/// connections may be deferred.
/// </remarks>
[GlobalClass]
public partial class SpeedometerNode : CanvasLayer
{
    private static readonly SpeedometerSettings Defaults = new();

    private SpeedReadout? _readout;
    private float _actual;
    private string? _value;

    /// <summary>The number to show, such as <c>128</c>. Connect it to the number label's <c>set_text</c>.</summary>
    [Signal] public delegate void ValueChangedEventHandler(string value);

    /// <summary>The unit to show beside the number, <c>km/h</c> or <c>mph</c>. Connect it to the unit label's <c>set_text</c>.</summary>
    [Signal] public delegate void UnitChangedEventHandler(string unit);

    /// <summary>
    /// Whether the screen is mirrored, passed on from <see cref="OnMirroredChanged"/>. Connect it to the
    /// <c>OnMirroredChanged</c> of the readout's <c>MirroredPlacementNode</c>, so it changes corner.
    /// </summary>
    [Signal] public delegate void MirroredChangedEventHandler(bool mirrored);

    /// <summary>The unit to show the speed in.</summary>
    [Export] public SpeedUnit Unit { get; set; } = SpeedUnit.KilometresPerHour;

    /// <summary>The fastest the shown speed changes; above the bike's acceleration and braking, so only sudden changes show.</summary>
    [Export(PropertyHint.Range, "1,500,1,or_greater,suffix:m/s²")]
    public float SlewRate { get; set; } = Defaults.SlewRate;

    public override void _Ready() => EmitSignal(SignalName.UnitChanged, Unit.Suffix());

    /// <summary>The bike's speed, in metres per second. Connect the bike's <c>SpeedChanged</c> here.</summary>
    public void OnBikeSpeedChanged(float speed)
    {
        _actual = speed;
        if (_readout is null)
            Show(SpeedReadout.Start(speed));
    }

    /// <summary>Whether the screen is mirrored, on a drive to screen left. Connect the driving root's <c>MirroredChanged</c> here.</summary>
    public void OnMirroredChanged(bool mirrored) => EmitSignal(SignalName.MirroredChanged, mirrored);

    public override void _Process(double delta)
    {
        if (_readout is { } readout)
            Show(readout.Step(_actual, (float)delta, new SpeedometerSettings { SlewRate = SlewRate }));
    }

    private void Show(SpeedReadout readout)
    {
        _readout = readout;
        var value = readout.Value(Unit);
        if (value == _value)
            return;
        _value = value;
        EmitSignal(SignalName.ValueChanged, value);
    }
}
