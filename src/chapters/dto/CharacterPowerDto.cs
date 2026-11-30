#nullable enable

using Godot;
using InteractiveFiction.Chapters.Models;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Chapters.Dto;

/// <summary>
/// Carries one character's power over the chapter, and the image to show them by, from the power shift screen's list
/// to the entry that shows it.
/// </summary>
public partial class CharacterPowerDto : RefCounted
{
    public Texture2D? Image { get; set; }

    public CharacterPower Value { get; set; } = new(new CharacterId(""), 0, 0);
}
