#nullable enable
using Godot;

namespace InteractiveFiction.Buildings.Dto;

/// <summary>Value snapshot. Mesh is retained by reference and never mutated after publication.</summary>
public partial class CustomBuildingRenderDto : RefCounted
{
    public ulong InstanceId { get; init; }
    public long Revision { get; init; }
    public Mesh? Mesh { get; init; }
    public Transform3D Placement { get; init; }
    public bool Removed { get; init; }
    public Color Color { get; init; }
    public float Width { get; init; }
    public float Energy { get; init; }

}
