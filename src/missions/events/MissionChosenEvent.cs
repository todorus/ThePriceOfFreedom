#nullable enable

using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Missions.Models;

namespace InteractiveFiction.Missions.Events;

/// <summary>
/// The player picked <paramref name="Mission"/> on the map: choice <paramref name="ChoiceIndex"/> of
/// <paramref name="Turn"/> of the story. The choice is not made yet: the story is suspended with it while the journey
/// is driven, and goes on once the drive is over.
/// </summary>
public sealed record MissionChosenEvent(string StoryId, int Turn, int ChoiceIndex, MissionChoice Mission)
    : IDomainEvent, ITelemetrySerializable
{
    /// <summary>Where the mission starts.</summary>
    public LocationId Start => Mission.Start;

    /// <summary>Where the mission goes.</summary>
    public LocationId Destination => Mission.Destination;

    public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() =>
    [
        new(nameof(StoryId), StoryId),
        new(nameof(Turn), Turn),
        new(nameof(ChoiceIndex), ChoiceIndex),
        new(nameof(Start), Start.Value),
        new(nameof(Destination), Destination.Value),
        new(nameof(MissionChoice.TimeLimit), Mission.TimeLimit?.TotalSeconds),
    ];
}
