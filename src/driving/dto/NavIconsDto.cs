#nullable enable

using System.Collections.Immutable;
using Godot;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Dto;

/// <summary>
/// Carries the nav display's icons, top to bottom, from <see cref="Nodes.NavigationNode"/> to its icon list, through a
/// signal, and whether they are mirrored, on a drive to screen left.
/// </summary>
public partial class NavIconsDto : RefCounted
{
    public ImmutableArray<NavIcon> Value { get; set; } = [];

    /// <summary>Whether the icons show mirrored left to right, as the drive runs to screen left.</summary>
    public bool Mirrored { get; set; }
}
