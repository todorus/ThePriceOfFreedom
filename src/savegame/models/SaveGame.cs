using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.SaveGames.Models;

/// <summary>
/// The one save game: where the story was, at a time it offered its choices on the map, and what the world's
/// features kept of the world then (<see cref="WorldSave"/>). Ink's state holds every variable, visit count and where
/// the story is; the world sections hold where everyone is, what they carry and the time.
/// </summary>
/// <param name="Story">The story as it was, awaiting the choices of its <see cref="SuspendedStory.Turn"/>.</param>
/// <param name="World">Each world save integration's section, by its <see cref="InteractiveFiction.World.Models.IWorldSaveIntegration.Name"/>.</param>
public sealed record SaveGame(SuspendedStory Story, ImmutableDictionary<string, JsonObject> World);
