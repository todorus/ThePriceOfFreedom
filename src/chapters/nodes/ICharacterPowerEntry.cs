#nullable enable

using InteractiveFiction.Chapters.Dto;

namespace InteractiveFiction.Chapters.Nodes;

/// <summary>
/// What <see cref="CharacterPowersNode"/> hands each entry it shows: one character's power over the chapter, with
/// their image. The root of its <c>Entry</c> scene implements it, and shows the power however it likes.
/// </summary>
public interface ICharacterPowerEntry
{
    /// <summary>The power to show: what it was at the chapter's start, what it is now, and whose it is.</summary>
    void ShowPower(CharacterPowerDto power);
}
