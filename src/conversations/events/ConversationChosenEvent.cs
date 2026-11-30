#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Conversations.Models;

namespace InteractiveFiction.Conversations.Events;

/// <summary>
/// The player picked <paramref name="Conversation"/> on the map: choice <paramref name="ChoiceIndex"/> of
/// <paramref name="Turn"/> of the story. The choice is not made yet: the player goes to the conversation's location
/// first, and the story goes on once they are there.
/// </summary>
public sealed record ConversationChosenEvent(string StoryId, int Turn, int ChoiceIndex, ConversationChoice Conversation)
    : IDomainEvent, ITelemetrySerializable
{
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(StoryId), StoryId),
        new(nameof(Turn), Turn),
        new(nameof(ChoiceIndex), ChoiceIndex),
        new(nameof(ConversationChoice.Location), Conversation.Location.Value),
    ];
}
