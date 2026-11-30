#nullable enable

using System;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// What <see cref="MapOptionsNode"/> hands each option it shows: the story's index of the option, its description and
/// how it looks. The root of its <c>Conversation</c> and <c>Mission</c> scenes implements it, and shows the option
/// however it likes.
/// </summary>
public interface IMapOptionEntry
{
    /// <summary>The option to show: the story's <paramref name="index"/> of it, what it is, and how it looks.</summary>
    void ShowOption(int index, string description, MapOptionLook look);
}

/// <summary>
/// An entry the player can point at and press with the mouse. <see cref="MapOptionsNode"/> passes on what it says,
/// with the index it was last handed. An entry that only shows its option does not implement it.
/// </summary>
public interface IMapOptionInput
{
    /// <summary>The mouse entered the entry of the option with this index.</summary>
    event Action<int>? OptionHovered;

    /// <summary>The mouse left the entry of the option with this index.</summary>
    event Action<int>? OptionUnhovered;

    /// <summary>The player pressed the entry of the option with this index.</summary>
    event Action<int>? OptionPressed;
}
