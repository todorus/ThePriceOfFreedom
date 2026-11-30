#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The nav display: how far the next split is and which of its lanes to take, or, once every split is behind, how far
/// the target is (<see cref="RouteNavigation"/>). It hands its label the distance with
/// <see cref="DistanceChangedEventHandler"/>, and its icon list the icons, top to bottom, with
/// <see cref="IconsChangedEventHandler"/>, each whenever it changes. It keeps showing a split until the bike comes out
/// of the leg of the fork it took, with no distance while the bike is in the fork. After a wrong fork, it reroutes
/// first (<see cref="NavGuidance"/>): for <see cref="RerouteSeconds"/> or <see cref="RerouteDistance"/>, whichever comes
/// first, it shows only its progress indicator (<see cref="ReroutingChangedEventHandler"/>) and hides the rest
/// (<see cref="GuidanceVisibilityChangedEventHandler"/>).
/// </summary>
/// <remarks>
/// <c>scenes/navigation.tscn</c> is this node with its panel in the bottom-right corner, wired up; on a drive to screen
/// left it moves its panel to the bottom-left corner (<see cref="MirroredChangedEventHandler"/>) and mirrors its icons
/// (<see cref="NavIconsDto.Mirrored"/>), since the speedometer takes the other corner. Connect the driving
/// root's <c>Prepared</c> to <see cref="OnPrepared"/>, its <c>RouteChanged</c> to <see cref="OnRouteChanged"/> and the
/// bike's <c>Moved</c> to <see cref="OnBikeMoved"/>; every connection may be deferred.
/// </remarks>
[GlobalClass]
public partial class NavigationNode : CanvasLayer
{
    private Drive? _drive;
    private string? _text;
    private ImmutableArray<NavIcon> _icons = [];
    private bool? _rerouting;
    private bool _mirrored;
    private float _path;
    private NavGuidance _guidance = new(3f, 1000f);

    /// <summary>The distance to show, such as <c>400 m</c>. Connect it to the label's <c>set_text</c>.</summary>
    [Signal] public delegate void DistanceChangedEventHandler(string text);

    /// <summary>The icons to show, top to bottom. Connect it to the icon list's <c>OnIconsChanged</c>.</summary>
    [Signal] public delegate void IconsChangedEventHandler(NavIconsDto icons);

    /// <summary>Whether the nav display is rerouting. Connect it to the progress indicator's <c>set_visible</c>.</summary>
    [Signal] public delegate void ReroutingChangedEventHandler(bool rerouting);

    /// <summary>
    /// Whether the icons and distance show: not while it reroutes. Connect it to their container's <c>set_visible</c>.
    /// </summary>
    [Signal] public delegate void GuidanceVisibilityChangedEventHandler(bool visible);

    /// <summary>
    /// Whether the screen is mirrored: <c>true</c> on a drive to screen left, told with every drive. Connect it to the
    /// <c>OnMirroredChanged</c> of the panel's <c>MirroredPlacementNode</c>, so it changes corner.
    /// </summary>
    [Signal] public delegate void MirroredChangedEventHandler(bool mirrored);

    /// <summary>The units to show the distance in.</summary>
    [ExportCategory("Distance")]
    [Export] public DistanceUnit Unit { get; set; } = DistanceUnit.Kilometres;

    /// <summary>How long, in seconds, it reroutes at most after the bike comes out of a wrong fork.</summary>
    [ExportCategory("Rerouting")]
    [Export(PropertyHint.Range, "0,10,0.1,or_greater,suffix:s")] public float RerouteSeconds { get; set; } = 3f;

    /// <summary>How far, in metres past the end of a wrong fork, the bike rides at most while it reroutes.</summary>
    [Export(PropertyHint.Range, "0,2000,10,or_greater,suffix:m")] public float RerouteDistance { get; set; } = 1000f;

    /// <summary>The drive to show the way on. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;
        _drive = drive;
        _path = 0;
        _rerouting = null;
        _guidance = new NavGuidance(RerouteSeconds, RerouteDistance);
        _mirrored = drive.Direction == TravelDirection.Left;
        // A new drive shows its icons afresh, even the same ones, as they may now face the other way.
        _icons = [];
        EmitSignal(SignalName.MirroredChanged, _mirrored);
        Update(0);
    }

    /// <summary>
    /// The drive, changed: a fork taken moves on to the next split, or to the finish. Connect the driving root's
    /// <c>RouteChanged</c> here; it may be deferred, and a version older than the one shown is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is not { } drive || !drive.Updates(_drive))
            return;
        _drive = drive;
        Update(0);
    }

    /// <summary>Where the bike is, and how far it has ridden along the road. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        _path = distance;
        Update(0);
    }

    /// <summary>Lets a reroute run its time.</summary>
    public override void _Process(double delta)
    {
        if (_guidance.Rerouting)
            Update((float)delta);
    }

    private void Update(float seconds)
    {
        if (_drive is not { } drive)
            return;
        _guidance = _guidance.Advance(drive, _path, seconds);
        Show(_guidance.Readout(drive, _path));
    }

    private void Show(NavReadout readout)
    {
        if (readout.Rerouting != _rerouting)
        {
            _rerouting = readout.Rerouting;
            EmitSignal(SignalName.ReroutingChanged, readout.Rerouting);
            EmitSignal(SignalName.GuidanceVisibilityChanged, !readout.Rerouting);
        }

        if (readout.Rerouting)
            return;

        var text = readout.Distance is { } distance ? DistanceReadout.Text(distance, Unit) : "";
        if (text != _text)
        {
            _text = text;
            EmitSignal(SignalName.DistanceChanged, text);
        }

        if (readout.Icons.SequenceEqual(_icons))
            return;
        _icons = readout.Icons;
        EmitSignal(SignalName.IconsChanged, new NavIconsDto { Value = readout.Icons, Mirrored = _mirrored });
    }
}
