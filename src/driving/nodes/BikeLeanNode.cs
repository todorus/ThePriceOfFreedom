#nullable enable

using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Leans the bike's body into its turns (<see cref="BikeLeanSettings"/>). It follows how far the rider turns the bike
/// and how fast it goes: at a crawl it stays upright, at <see cref="FullSpeed"/> a full turn lays it over by
/// <see cref="MaxLeanAngle"/>. Every physics tick it eases towards that lean at <see cref="LeanRate"/> and rolls itself
/// about its own front-to-back axis, so whatever sits under it leans with it. It is presentation only: the bike never
/// feels it.
/// </summary>
/// <remarks>
/// Put it under the bike where the body should roll about (the road, by default), and put the bike's meshes under it.
/// Never put the collision shape under it. Connect the bike's <c>SpeedChanged</c> to <see cref="OnBikeSpeedChanged"/>
/// and its <c>TurnChanged</c> to <see cref="OnBikeTurnChanged"/>; the connections may be deferred. It only sets its
/// rotation, so where it sits is up to the scene.
/// </remarks>
[GlobalClass]
public partial class BikeLeanNode : Node3D
{
    private static readonly BikeLeanSettings Defaults = new();

    private float _speed;
    private float _turn;
    private float _lean;

    /// <summary>How far the bike leans when turning fully at <see cref="FullSpeed"/> or faster.</summary>
    [ExportCategory("Lean")]
    [Export(PropertyHint.Range, "0,80,0.5,suffix:°")]
    public float MaxLeanAngle { get; set; } = Mathf.RadToDeg(Defaults.MaxAngle);

    /// <summary>How quickly the lean follows the turn and the speed; higher is snappier.</summary>
    [Export(PropertyHint.Range, "1,720,1,or_greater,suffix:°/s")]
    public float LeanRate { get; set; } = Mathf.RadToDeg(Defaults.Rate);

    /// <summary>The speed below which the bike does not lean at all.</summary>
    [ExportGroup("Speed window")]
    [Export(PropertyHint.Range, "0,400,1,or_greater,suffix:km/h")]
    public float StartSpeed { get; set; } = Defaults.StartSpeed;

    /// <summary>The speed from which a full turn leans the bike by <see cref="MaxLeanAngle"/>.</summary>
    [Export(PropertyHint.Range, "0,400,1,or_greater,suffix:km/h")]
    public float FullSpeed { get; set; } = Defaults.FullSpeed;

    /// <summary>The settings these exports describe.</summary>
    public BikeLeanSettings Settings => new()
    {
        MaxAngle = Mathf.DegToRad(MaxLeanAngle),
        StartSpeed = StartSpeed,
        FullSpeed = FullSpeed,
        Rate = Mathf.DegToRad(LeanRate),
    };

    /// <summary>The bike's speed, in metres per second. Connect the bike's <c>SpeedChanged</c> here.</summary>
    public void OnBikeSpeedChanged(float speed) => _speed = speed;

    /// <summary>
    /// How far the rider turns the bike, from −1 (fully to their right) to 1 (fully to their left). Connect the bike's
    /// <c>TurnChanged</c> here.
    /// </summary>
    public void OnBikeTurnChanged(float turn) => _turn = turn;

    public override void _PhysicsProcess(double delta)
    {
        var settings = Settings;
        _lean = BikeLean.Step(_lean, BikeLean.Target(_turn, _speed, settings), settings, (float)delta);
        // The bike's front is −Z, so turning about +Z tips its top towards −X: the rider's left.
        Basis = new Basis(Vector3.Back, _lean);
    }
}
