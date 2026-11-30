#nullable enable

using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Menu.Events;

/// <summary>
/// Asks the pause menu not to open any more, for as long as the scene it is in lasts, such as while a failed drive
/// waits for the player to restart or leave it. Every scene has a pause menu of its own, so the next scene's opens
/// again. A menu already open can still be resumed. Nothing answers it.
/// </summary>
public sealed record PauseLockRequestedEvent : IDomainEvent;
