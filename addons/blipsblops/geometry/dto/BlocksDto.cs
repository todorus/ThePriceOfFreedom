#nullable enable

using System.Collections.Immutable;
using Godot;

namespace BlipsAndBlops.Geometry.Dto;

/// <summary>Carries the <see cref="Block"/>s to draw from the node that lays them out to a <c>BlocksNode</c>, through a signal.</summary>
/// <remarks>Reference counted, so the blocks are freed once no node holds them.</remarks>
public partial class BlocksDto : RefCounted
{
    public ImmutableList<Block> Value { get; set; } = ImmutableList<Block>.Empty;
}
