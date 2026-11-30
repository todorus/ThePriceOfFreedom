using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// A story is loaded and waits for its functions. Every feature's story integration binds its functions on
/// <paramref name="Runtime"/> and answers with a <see cref="StoryIntegrationRegisteredEvent"/>. The story starts
/// once nothing it calls is missing.
/// </summary>
public sealed record StoryLoadedEvent(string StoryId, StoryRuntime Runtime) : IDomainEvent;
