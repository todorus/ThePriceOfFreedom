#nullable enable

using System.Collections.Immutable;
using Godot;

namespace InteractiveFiction.Chapters.Dto;

/// <summary>Carries every character's power over the chapter, in the order shown, from the power shift screen to its list.</summary>
public partial class CharacterPowersDto : RefCounted
{
    public ImmutableList<CharacterPowerDto> Value { get; set; } = [];
}
