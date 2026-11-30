using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Chapters.Events;

/// <summary>The screen shown for <paramref name="Turn"/> of the story <paramref name="StoryId"/> is done; the story may go on.</summary>
public sealed record StoryScreenFinishedEvent(string StoryId, int Turn) : IDomainEvent;
