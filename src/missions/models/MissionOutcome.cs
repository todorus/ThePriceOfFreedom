using System.Collections.Immutable;

namespace InteractiveFiction.Missions.Models;

/// <summary>
/// What a story hears of a mission once it is over: ink variables it declares (in <c>variables.ink</c>), which the
/// game sets before the story goes on from the mission's choice.
/// </summary>
public static class MissionOutcome
{
    /// <summary>
    /// Whether the bike arrived within the mission's time limit: <c>true</c> in time, or for a mission without one;
    /// <c>false</c> once the time ran out.
    /// </summary>
    public const string DeadlineMet = "mission_deadline_met";

    /// <summary>The variables a story suspended for a mission waits for.</summary>
    public static ImmutableHashSet<string> Awaited { get; } = ImmutableHashSet.Create(StringComparer.Ordinal, DeadlineMet);

    /// <summary>The variables to set once the mission is over, by name.</summary>
    public static ImmutableDictionary<string, object> Variables(bool deadlineMet) =>
        ImmutableDictionary<string, object>.Empty.Add(DeadlineMet, deadlineMet);
}
