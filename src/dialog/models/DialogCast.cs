using System.Collections.Immutable;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Dialog.Models;

/// <summary>
/// Who takes part in a dialogue, and who speaks now. A character joins the first time they speak; ink cannot look
/// ahead, and the writer decides who is in the scene by who speaks, or brings them on without a word
/// (<see cref="EnterStage"/>). They stay until the story has them leave the stage (<see cref="ExitStage"/>) or clears
/// it (<see cref="ClearStage"/>); speaking or entering again brings them back.
/// </summary>
/// <param name="Members">
/// Everyone taking part, in the order they first spoke. They stand in the order of their characters'
/// <see cref="Character.Order"/> (<see cref="Arranged"/>).
/// </param>
/// <param name="Speaker">Who speaks the line on show; <c>null</c> while it is narration.</param>
public sealed record DialogCast(ImmutableList<CharacterId> Members, CharacterId? Speaker)
{
    /// <summary>Nobody, before anyone speaks.</summary>
    public static DialogCast Empty { get; } = new([], null);

    /// <summary>The next line is spoken by <paramref name="speaker"/>, who joins if new, or is narration (<c>null</c>).</summary>
    public DialogCast Speak(CharacterId? speaker) =>
        speaker is { } id && !Members.Contains(id)
            ? new DialogCast(Members.Add(id), id)
            : this with { Speaker = speaker };

    /// <summary>
    /// <paramref name="member"/> joins, at the end, without speaking: whoever speaks still does. A member already in the
    /// cast changes nothing.
    /// </summary>
    public DialogCast Enter(CharacterId member) =>
        Members.Contains(member) ? this : this with { Members = Members.Add(member) };

    /// <summary>
    /// <paramref name="member"/> leaves: they are no longer a member, nor the speaker. Someone who is not a member
    /// changes nothing.
    /// </summary>
    public DialogCast Exit(CharacterId member) =>
        Members.Contains(member)
            ? new DialogCast(Members.Remove(member), Speaker == member ? null : Speaker)
            : this;

    /// <summary>The cast after a story's direction; a direction that is not about the stage changes nothing.</summary>
    public DialogCast Direct(IStoryDirection direction) => direction switch
    {
        ClearStage => Empty,
        EnterStage enter => Enter(enter.Character),
        ExitStage exit => Exit(exit.Character),
        _ => this,
    };

    /// <summary>
    /// The members as they stand in a row, left to right: by their character's <see cref="Character.Order"/> in
    /// <paramref name="world"/>, and those with the same order in the order they joined. A member the world does not
    /// hold has order 0.
    /// </summary>
    /// <exception cref="UnsupportedWorldTypeException">The world holds no characters.</exception>
    public ImmutableList<CharacterId> Arranged(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        // Every order is read first, so a world without characters throws however few members there are. OrderBy
        // is stable, so members with the same order keep the order they joined.
        return Members
            .Select(member => (Member: member, Order: world.Contains<Character>(member.Value) ? world.Get<Character>(member.Value).Order : 0))
            .ToList()
            .OrderBy(entry => entry.Order)
            .Select(entry => entry.Member)
            .ToImmutableList();
    }

    /// <summary>Whether <paramref name="member"/> is shown in full colour: they speak, or nobody does.</summary>
    public bool IsVibrant(CharacterId member) => Speaker is null || Speaker == member;

    /// <summary>Same members in the same order, and the same speaker.</summary>
    public bool Equals(DialogCast? other) =>
        other is not null && Speaker == other.Speaker && Members.SequenceEqual(other.Members);

    public override int GetHashCode() => HashCode.Combine(Speaker, Members.Count);
}
