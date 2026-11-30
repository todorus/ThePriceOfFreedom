using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace InteractiveFiction.World.Models;

/// <summary>
/// What a feature keeps of the world in a save game, and how it puts it back. The world knows no feature, so each
/// feature that changes the world at runtime writes its own section, next to its world extensions (e.g.
/// <c>CharacterSaveIntegration</c>), and the save game's composition root lists them.
/// </summary>
/// <remarks>
/// Only what changes while the game is played is saved, such as where a character is, never what the designer
/// authored, such as their name. A save is loaded onto the world as it starts, so authored data comes from the game
/// that loads it, and content changed since the save keeps its new values.
/// </remarks>
public interface IWorldSaveIntegration
{
    /// <summary>The section's name in the save file, such as <c>characters</c>. Unique among the integrations.</summary>
    string Name { get; }

    /// <summary>The section: what this feature keeps of <paramref name="world"/>. Values only, so it can be written as JSON.</summary>
    JsonObject Save(GameWorld world);

    /// <summary>
    /// Puts <paramref name="section"/> back into the world of <paramref name="transaction"/>, which holds the world as it
    /// starts. Whatever the section names that the world no longer holds, such as a character removed since the save,
    /// is skipped, and said in <see cref="WorldSaveLoaded.Warnings"/>.
    /// </summary>
    WorldSaveLoaded Load(WorldTransaction transaction, JsonObject section);
}

/// <summary>The transaction a section was loaded into, and what of it could not be put back.</summary>
public sealed record WorldSaveLoaded(WorldTransaction Transaction, ImmutableList<string> Warnings)
{
    /// <summary>The transaction loaded without a warning.</summary>
    public static WorldSaveLoaded Clean(WorldTransaction transaction) => new(transaction, []);
}
