using System.Collections.Immutable;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Story.Models;

/// <summary>What one <see cref="StoryRuntime.Read"/> produced.</summary>
/// <param name="Text">The line, without its trailing newline. Empty for a read that only ran logic.</param>
/// <param name="Tags">The line's ink tags, in order.</param>
/// <param name="Choices">The choices offered after the line; empty while the story can continue or once it ends.</param>
/// <param name="Transaction">The changes the read made, still to be committed.</param>
/// <param name="Directions">The directions the read gave, in the order its functions gave them.</param>
public sealed record StoryRead(
    string Text,
    ImmutableList<string> Tags,
    ImmutableList<StoryChoice> Choices,
    WorldTransaction Transaction,
    ImmutableList<IStoryDirection> Directions)
{
    public bool Equals(StoryRead? other) =>
        other is not null &&
        Text == other.Text &&
        Tags.SequenceEqual(other.Tags) &&
        Choices.SequenceEqual(other.Choices) &&
        Transaction.Equals(other.Transaction) &&
        Directions.SequenceEqual(other.Directions);

    public override int GetHashCode() =>
        HashCode.Combine(Text, Tags.Count, Choices.Count, Transaction, Directions.Count);
}

/// <summary>A choice the story offers.</summary>
/// <param name="Index">What to pass to <see cref="StoryRuntime.Choose"/>.</param>
/// <param name="Text">The choice as the player reads it.</param>
/// <param name="Tags">The choice's ink tags, in order.</param>
public sealed record StoryChoice(int Index, string Text, ImmutableList<string> Tags)
{
    public bool Equals(StoryChoice? other) =>
        other is not null && Index == other.Index && Text == other.Text && Tags.SequenceEqual(other.Tags);

    public override int GetHashCode() => HashCode.Combine(Index, Text, Tags.Count);

    public override string ToString() => $"{Index}: {Text}";
}
