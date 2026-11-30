using System.Collections.Immutable;

namespace InteractiveFiction.Story.Models;

/// <summary>An answer to a request for the story's source: the suspended story to go on from, or none.</summary>
public sealed record SuspensionAnswer(string RequestId, SuspendedStory? Suspended);

/// <summary>What became of values set on the suspended story: who took them, or why no one did.</summary>
public abstract record SuspensionVariablesResult
{
    private SuspensionVariablesResult()
    {
    }

    /// <summary>The suspended story <paramref name="StoryId"/> took the values.</summary>
    public sealed record Accepted(string StoryId) : SuspensionVariablesResult;

    /// <summary>The values were not taken, for <paramref name="Reason"/>; the held story is as it was.</summary>
    public sealed record Rejected(string Reason) : SuspensionVariablesResult;
}

/// <summary>
/// The story service's hold on a suspended story: the story it holds, and the requests for a story's source that wait
/// for it. A story that awaits variables (<see cref="SuspendedStory.Awaiting"/>) is held back from every request
/// until <see cref="Set"/> has given it each of them, so it never matters whether the values or the request arrive
/// first. A held story is handed out once, with the first answer; any other answer goes without one.
/// </summary>
public sealed record SuspensionHold
{
    /// <summary>A hold on nothing, with no one waiting.</summary>
    public static SuspensionHold Empty { get; } = new();

    /// <summary>The suspended story held, if any.</summary>
    public SuspendedStory? Held { get; init; }

    /// <summary>The requests for a story's source waiting for the held story's variables, in the order they came.</summary>
    public ImmutableList<string> Parked { get; init; } = [];

    /// <summary>Whether the held story still awaits variables, so requests wait.</summary>
    public bool Waiting => Held is { Awaiting.IsEmpty: false };

    /// <summary>
    /// Holds <paramref name="story"/> in place of any held before, which is dropped and given back as
    /// <c>Replaced</c>. Requests waiting are answered if the new story awaits nothing.
    /// </summary>
    public (SuspensionHold Hold, SuspendedStory? Replaced, ImmutableList<SuspensionAnswer> Answers) Hold(
        SuspendedStory story)
    {
        ArgumentNullException.ThrowIfNull(story);

        var (hold, answers) = (this with { Held = story }).Release();
        return (hold, Held, answers);
    }

    /// <summary>
    /// A request for a story's source: answered at once, with the held story if there is one, unless the held story
    /// still awaits variables. Then it waits, and is answered once the last of them is set.
    /// </summary>
    public (SuspensionHold Hold, ImmutableList<SuspensionAnswer> Answers) Request(string requestId)
    {
        ArgumentException.ThrowIfNullOrEmpty(requestId);

        return (this with { Parked = Parked.Add(requestId) }).Release();
    }

    /// <summary>
    /// Sets <paramref name="values"/> on the held story, to be set in ink when it goes on, and stops awaiting them.
    /// Every name must be one the held story awaits; otherwise nothing is set. Requests waiting are answered once the
    /// story awaits nothing more.
    /// </summary>
    public (SuspensionHold Hold, SuspensionVariablesResult Result, ImmutableList<SuspensionAnswer> Answers) Set(
        ImmutableDictionary<string, object> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        if (Held is not { } held)
            return (this, new SuspensionVariablesResult.Rejected("No story is suspended."), []);
        if (values.IsEmpty)
            return (this, new SuspensionVariablesResult.Rejected("No values were given."), []);

        var unexpected = values.Keys.Where(name => !held.Awaiting.Contains(name)).Order(StringComparer.Ordinal).ToList();
        if (unexpected.Count > 0)
            return (this, new SuspensionVariablesResult.Rejected(
                $"The suspended story \"{held.Id}\" does not await {Quoted(unexpected)}; it awaits " +
                $"{(held.Awaiting.IsEmpty ? "nothing" : Quoted(held.Awaiting.Order(StringComparer.Ordinal)))}."), []);

        var story = held with
        {
            Awaiting = held.Awaiting.Except(values.Keys),
            Variables = held.Variables.SetItems(values),
        };
        var (hold, answers) = (this with { Held = story }).Release();
        return (hold, new SuspensionVariablesResult.Accepted(held.Id), answers);
    }

    /// <summary>
    /// Drops the held story, if any, given back as <c>Dropped</c>, such as a mission left in the middle of its drive when
    /// a new game starts. Requests waiting for its variables are answered at once, without a story.
    /// </summary>
    public (SuspensionHold Hold, SuspendedStory? Dropped, ImmutableList<SuspensionAnswer> Answers) Drop()
    {
        var (hold, answers) = (this with { Held = null }).Release();
        return (hold, Held, answers);
    }

    /// <summary>Answers every waiting request, unless the held story still awaits variables.</summary>
    private (SuspensionHold Hold, ImmutableList<SuspensionAnswer> Answers) Release()
    {
        if (Waiting || Parked.IsEmpty)
            return (this, []);

        var answers = Parked.Select((id, i) => new SuspensionAnswer(id, i == 0 ? Held : null)).ToImmutableList();
        return (this with { Held = null, Parked = [] }, answers);
    }

    private static string Quoted(IEnumerable<string> names) => string.Join(", ", names.Select(name => $"\"{name}\""));
}
