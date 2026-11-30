using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.SaveGames.Events;

/// <summary>The game was saved: the story <paramref name="StoryId"/> at the choices of <paramref name="Turn"/>, to <paramref name="Path"/>.</summary>
public sealed record SaveGameSavedEvent(string StoryId, int Turn, string Path) : IDomainEvent;
