using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>
/// Keeps where every character is in a save game: the section <c>characters</c> holds, per character id, the
/// <see cref="Character.Location"/> (<c>null</c> for nowhere) and the time a story last moved them
/// (<see cref="Character.MovedAt"/>, <c>null</c> if none has), such as
/// <c>{"courier": {"location": "garage", "movedAt": null}}</c>. The player is one of the characters, so this keeps
/// where the player is too. Names, schedules and inventories are not kept here: the first two are authored, and the
/// items feature keeps inventories.
/// </summary>
public sealed class CharacterSaveIntegration : IWorldSaveIntegration
{
    public string Name => "characters";

    public JsonObject Save(GameWorld world)
    {
        var section = new JsonObject();
        foreach (var character in world.GetAll<Character>())
            section[character.Id.Value] = new JsonObject
            {
                ["location"] = character.Location?.Value,
                ["movedAt"] = character.MovedAt,
            };

        return section;
    }

    public WorldSaveLoaded Load(WorldTransaction transaction, JsonObject section)
    {
        var warnings = ImmutableList.CreateBuilder<string>();
        foreach (var (id, node) in section)
        {
            if (!transaction.World.Contains<Character>(id))
            {
                warnings.Add($"The character '{id}' is no character any more; where they were is skipped.");
                continue;
            }

            if (node is not JsonObject saved ||
                !TryRead(saved["location"], out string? location) ||
                !TryRead(saved["movedAt"], out uint? movedAt))
            {
                warnings.Add($"Where the character '{id}' was cannot be read; they start where the designer put them.");
                continue;
            }

            if (location is not null && transaction.World.Holds<Location>() && !transaction.World.Contains<Location>(location))
            {
                warnings.Add($"The character '{id}' was at '{location}', which is no location any more; they start where the designer put them.");
                continue;
            }

            var character = transaction.World.Get<Character>(id);
            var loaded = character with
            {
                Location = location is null ? null : new LocationId(location),
                MovedAt = movedAt,
            };
            if (loaded != character)
                transaction = transaction.Set(loaded);
        }

        return new WorldSaveLoaded(transaction, warnings.ToImmutable());
    }

    private static bool TryRead(JsonNode? node, out string? value)
    {
        value = null;
        return node is null || (node is JsonValue json && json.TryGetValue(out value));
    }

    private static bool TryRead(JsonNode? node, out uint? value)
    {
        value = null;
        if (node is null)
            return true;
        if (node is not JsonValue json || !json.TryGetValue<uint>(out var read))
            return false;
        value = read;
        return true;
    }
}
