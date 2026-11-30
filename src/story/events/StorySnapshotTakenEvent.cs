#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Story.Events;

/// <summary>
/// The story as it is while it offers its choices: ink's state, the turn, and the world it read them with. A story node
/// restored from it offers the same choices at the same turn (see <see cref="StorySuspendedEvent"/>).
/// </summary>
/// <param name="RequestId">The <see cref="StorySnapshotRequestedEvent.RequestId"/> this answers.</param>
/// <param name="Story">The story, awaiting nothing, with its turn and ink's state.</param>
/// <param name="World">The latest world the story node holds.</param>
/// <param name="Revision">That world's revision.</param>
public sealed record StorySnapshotTakenEvent(string RequestId, SuspendedStory Story, GameWorld World, long Revision)
    : IDomainEvent, ITelemetrySerializable
{
    /// <summary>The ids, the turn and the revision; never ink's state or the whole world.</summary>
    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(RequestId), RequestId),
        new("StoryId", Story.Id),
        new("Turn", Story.Turn),
        new(nameof(Revision), Revision),
    ];
}
