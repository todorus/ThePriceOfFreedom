using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story node made the choice of a <see cref="StorySuspendRequestedEvent"/> and stopped, or a save game is
/// continued: this is the story to go on from. The story service keeps it, in place of any it held, and answers with a
/// <see cref="StorySuspensionStoredEvent"/>. Telemetry writes only the story's id.
/// </summary>
public sealed record StorySuspendedEvent(string RequestId, SuspendedStory Story) : IDomainEvent;
