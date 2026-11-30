using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.SaveGames.Models;

/// <summary>What became of reading a save file: the save game, or why it cannot be played.</summary>
public abstract record SaveGameRead
{
    private SaveGameRead()
    {
    }

    public sealed record Loaded(SaveGame Save) : SaveGameRead;

    public sealed record Unreadable(string Reason) : SaveGameRead;
}

/// <summary>
/// The save file: JSON, holding values only, so a file edited by hand cannot run code.
/// <code>
/// {
///   "version": 1,
///   "story": { "id": "res://…/story.json", "turn": 42, "state": "&lt;ink's saved state&gt;" },
///   "world": { "characters": { … }, "items": { … }, "time": { "now": 0 } }
/// }
/// </code>
/// Ink's state is kept as the string ink wrote, so it is read back exactly as written.
/// </summary>
public static class SaveGameFormat
{
    /// <summary>The version this game writes, and the only one it reads.</summary>
    public const int Version = 1;

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>The save file's text for <paramref name="save"/>.</summary>
    public static string Write(SaveGame save)
    {
        ArgumentNullException.ThrowIfNull(save);

        var world = new JsonObject();
        foreach (var (name, section) in save.World.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            world[name] = section.DeepClone();

        var root = new JsonObject
        {
            ["version"] = Version,
            ["story"] = new JsonObject
            {
                ["id"] = save.Story.Id,
                ["turn"] = save.Story.Turn,
                ["state"] = save.Story.State,
            },
            ["world"] = world,
        };
        return root.ToJsonString(Indented);
    }

    /// <summary>The save game in <paramref name="text"/>, or why it cannot be played.</summary>
    public static SaveGameRead Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new SaveGameRead.Unreadable("The save file is empty.");

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(text);
        }
        catch (JsonException exception)
        {
            return new SaveGameRead.Unreadable($"The save file is not JSON: {exception.Message}");
        }

        if (root is not JsonObject file)
            return new SaveGameRead.Unreadable("The save file does not hold a save game.");
        if (!TryGet(file["version"], out int version) || version != Version)
            return new SaveGameRead.Unreadable(
                $"The save file is version {file["version"]?.ToJsonString() ?? "(none)"}; this game reads version {Version}.");
        if (file["story"] is not JsonObject story ||
            !TryGet(story["id"], out string? id) || string.IsNullOrEmpty(id) ||
            !TryGet(story["turn"], out int turn) || turn < 0 ||
            !TryGet(story["state"], out string? state) || string.IsNullOrEmpty(state))
            return new SaveGameRead.Unreadable("The save file's story has no id, turn or state.");

        var sections = ImmutableDictionary.CreateBuilder<string, JsonObject>(StringComparer.Ordinal);
        if (file["world"] is { } worldNode)
        {
            if (worldNode is not JsonObject world)
                return new SaveGameRead.Unreadable("The save file's world is not a list of sections.");
            foreach (var (name, node) in world)
            {
                if (node is not JsonObject section)
                    return new SaveGameRead.Unreadable($"The save file's world section '{name}' is not an object.");
                sections[name] = (JsonObject)section.DeepClone();
            }
        }

        return new SaveGameRead.Loaded(new SaveGame(new SuspendedStory(id, turn, state), sections.ToImmutable()));
    }

    private static bool TryGet<T>(JsonNode? node, out T? value)
    {
        value = default;
        try
        {
            return node is JsonValue json && json.TryGetValue(out value);
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException)
        {
            return false;
        }
    }
}
