#nullable enable

using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story service holds no suspended story now; <paramref name="StoryId"/> is the one it dropped, or <c>null</c> if it
/// held none. Answers the <see cref="StorySuspensionDropRequestedEvent"/> with this <paramref name="RequestId"/>.
/// </summary>
public sealed record StorySuspensionDroppedEvent(string RequestId, string? StoryId) : IDomainEvent;
