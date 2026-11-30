using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>The game could not be saved, for <paramref name="Reason"/>; the save game before it is kept.</summary>
public sealed record SaveGameSaveFailedEvent(string StoryId, int Turn, string Reason) : IDomainEvent;
