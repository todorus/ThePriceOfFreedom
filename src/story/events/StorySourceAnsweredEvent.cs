#nullable enable

using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// Answers a <see cref="StorySourceRequestedEvent"/> with the story a writer imported, or with none, in which case
/// the story node plays its own placeholder, and with the story suspended to go on from, if any. A node goes on from
/// <paramref name="Suspended"/> only if it plays that story. The service hands a suspended story out once. Telemetry
/// writes only the stories' ids.
/// </summary>
public sealed record StorySourceAnsweredEvent(string RequestId, ImportedStory? Story, SuspendedStory? Suspended = null)
    : IDomainEvent;
