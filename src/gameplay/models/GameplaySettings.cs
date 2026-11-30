using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Gameplay.Models;

/// <summary>
/// The rules the designer chooses for the whole game. The world holds one instance, under <see cref="TheId"/>; a
/// world without one plays by <see cref="Default"/>.
/// </summary>
/// <param name="Id">Always <see cref="TheId"/> for the instance the game reads.</param>
/// <param name="CharactersFollowSchedules">
/// Whether characters follow their daily schedule. When it is off, a character is where the designer started them
/// until a story moves them, and their schedule is ignored. When it is on, a character is where their schedule puts
/// them, and a story's move lasts only for the rest of the time slot it was made in.
/// </param>
public sealed record GameplaySettings(GameplaySettingsId Id, bool CharactersFollowSchedules)
    : IIdentifiable<GameplaySettingsId>
{
    /// <summary>The id the game reads the settings under.</summary>
    public static readonly GameplaySettingsId TheId = new("gameplay");

    /// <summary>The settings of a world the designer gave none: stories alone move characters.</summary>
    public static readonly GameplaySettings Default = new(TheId, CharactersFollowSchedules: false);
}
