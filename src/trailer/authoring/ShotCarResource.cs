#nullable enable

using System.Collections.Generic;
using Godot;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Authoring;

/// <summary>
/// A car placed by hand in a shot, relative to the hero point: the bike's frozen position. It is never cleared out of
/// the bike's way, so it can sit right beside the trail.
/// </summary>
[Tool]
[GlobalClass]
public partial class ShotCarResource : Resource
{
    private int _lane = 2;
    private float _along = 8f;
    private float _nudge;
    private float _yaw;
    private int _carType;
    private int _paletteIndex = -1;
    private Color _color = new(0.85f, 0.85f, 0.88f);

    /// <summary>Its lane: 0 is the lane nearest screen down in the game, the rightmost travelling right.</summary>
    [ExportCategory("Placement")]
    [Export(PropertyHint.Range, "0,8,1,or_greater")]
    public int Lane { get => _lane; set => Set(ref _lane, value); }

    /// <summary>How far ahead of the hero point it stands, along the road; behind it when negative.</summary>
    [Export(PropertyHint.Range, "-200,200,0.1,or_less,or_greater,suffix:m")]
    public float Along { get => _along; set => Set(ref _along, value); }

    /// <summary>How far off its lane's middle it stands, positive to the rider's left.</summary>
    [Export(PropertyHint.Range, "-4,4,0.05,or_less,or_greater,suffix:m")]
    public float Nudge { get => _nudge; set => Set(ref _nudge, value); }

    /// <summary>How far it turns off the road's direction, positive to the rider's left, as in a lane change.</summary>
    [Export(PropertyHint.Range, "-45,45,0.5,suffix:°")]
    public float Yaw { get => _yaw; set => Set(ref _yaw, value); }

    /// <summary>Which of the traffic's car types it is, in the order of the shot scene's <c>Traffic.CarTypes</c>.</summary>
    [ExportCategory("Car")]
    [Export(PropertyHint.Range, "0,8,1,or_greater")]
    public int CarType { get => _carType; set => Set(ref _carType, value); }

    /// <summary>Which colour of the traffic's palette it is painted; −1 paints it <see cref="Color"/> instead.</summary>
    [ExportCategory("Paint")]
    [Export(PropertyHint.Range, "-1,16,1,or_greater")]
    public int PaletteIndex { get => _paletteIndex; set => Set(ref _paletteIndex, value); }

    /// <summary>Its colour when <see cref="PaletteIndex"/> is −1.</summary>
    [Export]
    public Color Color { get => _color; set => Set(ref _color, value); }

    /// <summary>Where it stands, and which type of car it is.</summary>
    public ShotCarSpec ToCarSpec() => new(Lane, Along, Nudge, Yaw, CarType);

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
