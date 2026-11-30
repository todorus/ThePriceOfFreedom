#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// How hard the bike's rear tyre skids while the rider brakes (<see cref="SkidSettings"/>): the brake, scaled by the
/// bike's speed, from nothing at <see cref="StartSpeed"/> to the full brake at <see cref="FullSpeed"/>. It follows the
/// bike's speed and the rider's throttle and hands the skid, from 0 to 1, to the skid sound and the burnout smoke with
/// <see cref="SkidChangedEventHandler"/>, whenever it changes. It is presentation only: the bike never feels it.
/// </summary>
/// <remarks>
/// Connect the bike's <c>SpeedChanged</c> to <see cref="OnBikeSpeedChanged"/> and its <c>ThrottleChanged</c> to
/// <see cref="OnBikeThrottleChanged"/>; the connections may be deferred.
/// </remarks>
[GlobalClass]
public partial class SkidNode : Node
{
    private static readonly SkidSettings Defaults = new();

    private float _speed;
    private float _throttle;
    private float? _amount;

    /// <summary>
    /// How hard the tyre skids, from 0 (not at all) to 1 (full brake at <see cref="FullSpeed"/> or faster). Connect it
    /// to the engine sound's and the burnout smoke's <c>OnSkidChanged</c>.
    /// </summary>
    [Signal] public delegate void SkidChangedEventHandler(float amount);

    /// <summary>The speed where braking begins to skid.</summary>
    [ExportGroup("Speed window")]
    [Export(PropertyHint.Range, "0,400,1,or_greater,suffix:km/h")]
    public float StartSpeed { get; set; } = Defaults.StartSpeed;

    /// <summary>The speed where the skid is as strong as the brake.</summary>
    [Export(PropertyHint.Range, "0,400,1,or_greater,suffix:km/h")]
    public float FullSpeed { get; set; } = Defaults.FullSpeed;

    /// <summary>The settings these exports describe.</summary>
    public SkidSettings Settings => new() { StartSpeed = StartSpeed, FullSpeed = FullSpeed };

    /// <summary>The bike's speed, in metres per second. Connect the bike's <c>SpeedChanged</c> here.</summary>
    public void OnBikeSpeedChanged(float speed)
    {
        _speed = speed;
        Hand();
    }

    /// <summary>
    /// How hard the rider asks the bike to go, from −1 (full brake) to 1 (full throttle). Connect the bike's
    /// <c>ThrottleChanged</c> here.
    /// </summary>
    public void OnBikeThrottleChanged(float throttle)
    {
        _throttle = throttle;
        Hand();
    }

    private void Hand()
    {
        var amount = Settings.Amount(SpeedUnit.KilometresPerHour.FromMetresPerSecond(_speed), _throttle);
        if (amount == _amount)
            return;
        _amount = amount;
        EmitSignal(SignalName.SkidChanged, amount);
    }
}
