#nullable enable

using System.Collections.Immutable;
using Godot;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Dto;

/// <summary>
/// Carries map options, each with how it looks, from the map's markers to a <see cref="Nodes.MapOptionsNode"/> that
/// shows them, through a signal: the options at one location, or the ones listed beside the map.
/// </summary>
public partial class MapOptionsDto : RefCounted
{
    public ImmutableList<MapOptionView> Value { get; set; } = ImmutableList<MapOptionView>.Empty;
}
