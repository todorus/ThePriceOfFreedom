using System.Collections.Immutable;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Dto;

public sealed record CarPlacement(TrafficCarId Id, Transform3D Transform);

/// <summary>Complete immutable car placements; safe to retain across deferred signal delivery.</summary>
public partial class TrafficFrameDto : RefCounted
{
    public long Generation { get; init; }
    public long Sequence { get; init; }
    public ImmutableList<CarPlacement> Cars { get; init; } = ImmutableList<CarPlacement>.Empty;
}
