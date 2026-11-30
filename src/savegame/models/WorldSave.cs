using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.SaveGames.Models;

/// <summary>
/// The composition root of what a save game keeps of the world: every feature's <see cref="IWorldSaveIntegration"/>.
/// A feature that changes the world while the game is played adds its integration here.
/// </summary>
public static class WorldSave
{
    /// <summary>The integrations a save game is written and loaded with, in order.</summary>
    public static ImmutableList<IWorldSaveIntegration> All { get; } =
    [
        new CharacterSaveIntegration(),
        new ItemSaveIntegration(),
        new TimeSaveIntegration(),
    ];

    /// <summary>Each integration's section of <paramref name="world"/>, by name.</summary>
    public static ImmutableDictionary<string, JsonObject> Save(GameWorld world, IEnumerable<IWorldSaveIntegration>? integrations = null)
    {
        ArgumentNullException.ThrowIfNull(world);

        return (integrations ?? All).ToImmutableDictionary(integration => integration.Name, integration => integration.Save(world));
    }

    /// <summary>
    /// Puts <paramref name="sections"/> back into the world of <paramref name="transaction"/>, integration by
    /// integration in order, so each sees what the ones before it loaded. A section the save does not hold leaves that
    /// feature as the world starts; a section no integration reads is skipped with a warning.
    /// </summary>
    public static WorldSaveLoaded Load(
        WorldTransaction transaction,
        ImmutableDictionary<string, JsonObject> sections,
        IEnumerable<IWorldSaveIntegration>? integrations = null)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(sections);

        var list = (integrations ?? All).ToImmutableList();
        var warnings = ImmutableList.CreateBuilder<string>();
        foreach (var integration in list)
        {
            if (!sections.TryGetValue(integration.Name, out var section))
                continue;

            var loaded = integration.Load(transaction, section);
            transaction = loaded.Transaction;
            warnings.AddRange(loaded.Warnings);
        }

        foreach (var name in sections.Keys.Where(name => list.All(integration => integration.Name != name)).Order(StringComparer.Ordinal))
            warnings.Add($"The save holds a section '{name}' that nothing in the game reads; it is skipped.");

        return new WorldSaveLoaded(transaction, warnings.ToImmutable());
    }
}
