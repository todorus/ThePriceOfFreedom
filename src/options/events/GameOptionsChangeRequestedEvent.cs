using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Options.Events;

/// <summary>
/// Asks the <c>GameOptions</c> autoload to play with, and keep, these options, as an options screen does. It brings them
/// within their bounds, saves them to the player's options file and answers with exactly one
/// <see cref="GameOptionsChangedEvent"/> carrying <paramref name="RequestId"/>, or one
/// <see cref="GameOptionsChangeRejectedEvent"/> if they could not be saved.
/// </summary>
/// <param name="RequestId">An id the requester picks, to tell its answer apart.</param>
/// <param name="Options">The options wanted.</param>
public sealed record GameOptionsChangeRequestedEvent(string RequestId, GameOptions Options) : IDomainEvent;
