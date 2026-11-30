#nullable enable

using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Shows how far the bike still has to go to the drive's target, in <see cref="Unit"/>. It hands the text to show to
/// its label with <see cref="TextChangedEventHandler"/>, whenever the text changes.
/// </summary>
/// <remarks>
/// <c>scenes/remaining_distance.tscn</c> is this node with its label in the bottom-right corner, wired up. Connect the
/// driving root's <c>Prepared</c> to <see cref="OnPrepared"/>, its <c>RouteChanged</c> to <see cref="OnRouteChanged"/> and
/// the bike's <c>Moved</c> to <see cref="OnBikeMoved"/>; every connection may be deferred.
/// </remarks>
[GlobalClass]
public partial class RemainingDistanceNode : CanvasLayer
{
    private Drive? _drive;
    private string? _text;
    private float _path;

    /// <summary>The text to show, such as <c>2.4 km</c>. Connect it to the label's <c>set_text</c>.</summary>
    [Signal] public delegate void TextChangedEventHandler(string text);

    /// <summary>The units to show the distance in.</summary>
    [Export] public DistanceUnit Unit { get; set; } = DistanceUnit.Kilometres;

    /// <summary>The drive whose target to count down to. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;
        _drive = drive;
        _path = 0;
        Show(drive.Remaining(_path));
    }

    /// <summary>
    /// The drive, changed: a detour taken pushes the target back. Connect the driving root's <c>RouteChanged</c> here;
    /// it may be deferred, and a version older than the one shown is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        Show(drive.Remaining(_path));
    }

    /// <summary>Where the bike is, and how far it has ridden along the road. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        _path = distance;
        if (_drive is { } drive)
            Show(drive.Remaining(distance));
    }

    private void Show(float remaining)
    {
        var text = DistanceReadout.Text(remaining, Unit);
        if (text == _text)
            return;
        _text = text;
        EmitSignal(SignalName.TextChanged, text);
    }
}
