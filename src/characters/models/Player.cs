using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Characters.Models;

/// <summary>
/// Which character the player plays. The world holds one instance, under <see cref="TheId"/>; a world without one has
/// no player character. Read it with <see cref="CharacterWorldExtensions.PlayerCharacter"/>.
/// </summary>
/// <param name="Id">Always <see cref="TheId"/> for the instance the game reads.</param>
/// <param name="Character">The character the player plays. Where they are is where the player is.</param>
public sealed record Player(PlayerId Id, CharacterId Character) : IIdentifiable<PlayerId>
{
    /// <summary>The id the game reads the player under.</summary>
    public static readonly PlayerId TheId = new("player");

    /// <summary>The player, playing <paramref name="character"/>.</summary>
    public static Player Playing(CharacterId character) => new(TheId, character);
}
