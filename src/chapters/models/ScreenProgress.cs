namespace InteractiveFiction.Chapters.Models;

/// <summary>
/// How far one shown screen is: the screen node shows it until its animation has finished and every request it made
/// of the story has been answered, in either order. Each change returns a new progress.
/// </summary>
/// <remarks>
/// An answer carries the request id it answers, and the animation's end the turn it was played for, so an answer or
/// an animation that belongs to an earlier screen is ignored.
/// </remarks>
/// <param name="StoryId">The story the screen is shown for.</param>
/// <param name="Turn">The story's turn of the screen's line; the screen answers with it once finished.</param>
public sealed record ScreenProgress(string StoryId, int Turn)
{
    /// <summary>The request to the story still waiting for its answer; <c>null</c> when none waits.</summary>
    public string? Pending { get; init; }

    /// <summary>Whether the screen's animation has finished.</summary>
    public bool Animated { get; init; }

    /// <summary>Whether the screen is done: its animation has finished and nothing waits for an answer.</summary>
    public bool IsFinished => Animated && Pending is null;

    /// <summary>A request to the story was made, with this id; the screen waits for its answer.</summary>
    public ScreenProgress Request(string requestId)
    {
        ArgumentException.ThrowIfNullOrEmpty(requestId);
        return this with { Pending = requestId };
    }

    /// <summary>Whether <paramref name="requestId"/> is the request the screen waits for.</summary>
    public bool Awaits(string requestId) => Pending is not null && Pending == requestId;

    /// <summary>The request <paramref name="requestId"/> was answered; an answer to another request changes nothing.</summary>
    public ScreenProgress Answered(string requestId) => Awaits(requestId) ? this with { Pending = null } : this;

    /// <summary>The screen's animation has finished.</summary>
    public ScreenProgress AnimationFinished() => this with { Animated = true };
}
