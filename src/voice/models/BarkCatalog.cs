using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;

namespace InteractiveFiction.Voice.Models;

/// <summary>A recording a bark lists: its file, and whether that file is there.</summary>
/// <param name="Path">The file, e.g. <c>res://content/characters/_general/Bye 1.wav</c>.</param>
/// <param name="Exists">Whether the file is there. A missing one cannot play.</param>
public sealed record BarkClip(string Path, bool Exists);

/// <summary>A bark registered on a character: its id and its recordings, in variation order.</summary>
/// <param name="Id">The id writers use, e.g. <c>bye</c>.</param>
/// <param name="ResourcePath">The bark's resource, e.g. <c>res://content/characters/_general/barks/bye.tres</c>.</param>
/// <param name="Clips">The recordings it lists, the first being variation 1. Missing files stay in.</param>
/// <param name="EmptySlots">How many of its clip slots are empty. The game skips them.</param>
public sealed record RegisteredBark(string Id, string ResourcePath, ImmutableList<BarkClip> Clips, int EmptySlots)
{
    /// <summary>The recordings that can play: how many variations the bark has in the game.</summary>
    public int Playable => Clips.Count(clip => clip.Exists);

    /// <summary>The recordings whose files are missing.</summary>
    public IEnumerable<BarkClip> Missing => Clips.Where(clip => !clip.Exists);

    public bool Equals(RegisteredBark? other) =>
        other is not null && Id == other.Id && ResourcePath == other.ResourcePath &&
        Clips.SequenceEqual(other.Clips) && EmptySlots == other.EmptySlots;

    public override int GetHashCode() => HashCode.Combine(Id, ResourcePath, Clips.Count, EmptySlots);
}

/// <summary>A character's barks, in the order the character lists them.</summary>
/// <param name="Character">Who has them.</param>
/// <param name="Name">The character's display name.</param>
/// <param name="Barks">Their barks; when two share an id, the first is the one that plays.</param>
public sealed record CharacterBarks(CharacterId Character, string Name, ImmutableList<RegisteredBark> Barks)
{
    /// <summary>
    /// The bark that plays for <paramref name="id"/>, matched without regard to capitalisation, an exact match winning,
    /// as <c>CharacterResource.GetBark</c> does in the game. <c>null</c> when there is none.
    /// </summary>
    public RegisteredBark? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        RegisteredBark? caseless = null;
        foreach (var bark in Barks)
        {
            if (bark.Id == id)
                return bark;
            if (caseless is null && string.Equals(bark.Id, id, StringComparison.OrdinalIgnoreCase))
                caseless = bark;
        }
        return caseless;
    }

    public bool Equals(CharacterBarks? other) =>
        other is not null && Character == other.Character && Name == other.Name && Barks.SequenceEqual(other.Barks);

    public override int GetHashCode() => HashCode.Combine(Character, Name, Barks.Count);
}

/// <summary>Every character's barks: what the integration report checks a story's barked lines against.</summary>
public sealed record BarkCatalog(ImmutableList<CharacterBarks> Characters)
{
    /// <summary>The ids of every character in the catalog.</summary>
    public IEnumerable<CharacterId> Ids => Characters.Select(character => character.Character);

    /// <summary>The barks of <paramref name="character"/>; <c>null</c> when the catalog does not hold them.</summary>
    public CharacterBarks? Of(CharacterId character) =>
        Characters.FirstOrDefault(entry => entry.Character == character);

    /// <summary>
    /// The other characters that list the same bark resource, so do not have a voice of their own for it, such as the
    /// placeholder library every character shares.
    /// </summary>
    public ImmutableList<CharacterId> SharedWith(CharacterId character, RegisteredBark bark)
    {
        ArgumentNullException.ThrowIfNull(bark);
        return Characters
            .Where(entry => entry.Character != character &&
                            entry.Barks.Any(other => other.ResourcePath == bark.ResourcePath))
            .Select(entry => entry.Character)
            .ToImmutableList();
    }

    public bool Equals(BarkCatalog? other) => other is not null && Characters.SequenceEqual(other.Characters);

    public override int GetHashCode() => Characters.Count;
}
