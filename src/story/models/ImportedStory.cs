using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// A story a writer imported to test: the JSON that inky exports, checked to be playable ink. Telemetry writes only
/// its <paramref name="Id"/>, never the JSON.
/// </summary>
/// <param name="Id">Which story this is, such as <c>import:story.ink.json</c>; it becomes the story's id.</param>
/// <param name="Json">The compiled story.</param>
public sealed record ImportedStory(string Id, string Json) : IIdentifiable;
