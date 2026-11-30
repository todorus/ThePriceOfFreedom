using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Story.Models;

/// <summary>
/// A story put aside while the scene that plays it is gone, such as during a drive, to go on from once a story node
/// plays it again. Telemetry writes only its <paramref name="Id"/>, never the state.
/// </summary>
/// <param name="Id">The id of the story, which the node that resumes it must play.</param>
/// <param name="Turn">The turn the story was suspended at; the story goes on with the turns after it.</param>
/// <param name="State">Ink's saved state (<see cref="StoryRuntime.SaveState"/>).</param>
public sealed record SuspendedStory(string Id, int Turn, string State) : IIdentifiable
{
    /// <summary>
    /// The ink variables still to come before the story may go on, such as the outcome of the mission it was suspended
    /// for. The story service holds the story back until each has a value in <see cref="Variables"/>.
    /// </summary>
    public ImmutableHashSet<string> Awaiting { get; init; } = ImmutableHashSet<string>.Empty;

    /// <summary>The ink variables to set when the story goes on, over the values in <see cref="State"/>.</summary>
    public ImmutableDictionary<string, object> Variables { get; init; } = ImmutableDictionary<string, object>.Empty;
}
