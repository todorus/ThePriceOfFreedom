#nullable enable

using Godot;

namespace InteractiveFiction.Buildings.Dto;

/// <summary>A complete placement snapshot, safe to retain and deliver after the source node has been freed.</summary>
public partial class CustomBuildingFootprintDto : RefCounted
{
    public ulong InstanceId { get; init; }
    public long Revision { get; init; }
    public Aabb Bounds { get; init; }
    public Transform3D Placement { get; init; }
    public bool Removed { get; init; }
}
