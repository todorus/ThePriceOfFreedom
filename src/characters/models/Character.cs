using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>
/// A character the player can visit. Where they are depends on the game's <c>GameplaySettings</c>: stories move
/// them (<see cref="Location"/>), or they follow their <see cref="Schedule"/> and a story's move lasts only for the
/// rest of the time slot it was made in.
/// </summary>
/// <param name="Id">The id writers reference in scripts.</param>
/// <param name="Name">The name the game displays.</param>
/// <param name="Schedule">
/// Where the character is during each time slot, the same every day, when characters follow schedules: entry
/// <c>i</c> is the location for the day's slot <c>i</c>. A character stays somewhere for several slots by repeating
/// the location. A <c>null</c> entry puts the character nowhere during that slot.
/// </param>
public sealed record Character(CharacterId Id, string Name, ImmutableList<LocationId?> Schedule)
    : IIdentifiable<CharacterId>, IInventoryHolder
{
    /// <summary>
    /// Where the designer started the character or a story last moved them; <c>null</c> for nowhere.
    /// </summary>
    public LocationId? Location { get; init; }

    /// <summary>The time (<c>GameWorld.Now</c>) a story last moved the character; <c>null</c> if none has.</summary>
    public uint? MovedAt { get; init; }

    /// <summary>
    /// Where the character stands in a row of characters, such as a conversation's cast: lower stands further left,
    /// higher further right. Characters with the same order stand in the order they joined the row. 0 unless the
    /// designer gave them one.
    /// </summary>
    public int Order { get; init; }

    /// <summary>What the character carries. Empty unless the designer gave them starting items.</summary>
    public Inventory Inventory { get; init; } = Inventory.Empty;

    IInventoryHolder IInventoryHolder.WithInventory(Inventory inventory) => this with { Inventory = inventory };

    /// <summary>The character moved to <paramref name="location"/>, or nowhere, at time <paramref name="now"/>.</summary>
    public Character MoveTo(LocationId? location, uint now) => this with { Location = location, MovedAt = now };

    /// <summary>
    /// The location the schedule gives for the slot at <paramref name="slotIndex"/>. A schedule shorter than the day
    /// falls back to its last entry for the remaining slots; an empty schedule puts the character nowhere
    /// (<c>null</c>).
    /// </summary>
    public LocationId? ScheduledAt(int slotIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slotIndex);

        if (Schedule.IsEmpty)
            return null;

        return Schedule[Math.Min(slotIndex, Schedule.Count - 1)];
    }

    /// <summary>
    /// Where the character is during the slot at <paramref name="slotIndex"/> unless a story moves them in it: their
    /// schedule's entry when <paramref name="followSchedules"/>, otherwise <see cref="Location"/>, which only a story
    /// changes.
    /// </summary>
    public LocationId? LocationDuring(int slotIndex, bool followSchedules) =>
        followSchedules ? ScheduledAt(slotIndex) : Location;

    /// <summary>
    /// Where the character is at time <paramref name="now"/>, which falls in the slot at <paramref name="slotIndex"/>.
    /// With schedules, a story's move holds while the time is the one it was made at; once time moves on, the
    /// character is back on their schedule.
    /// </summary>
    public LocationId? LocationNow(uint now, int slotIndex, bool followSchedules) =>
        followSchedules && MovedAt == now ? Location : LocationDuring(slotIndex, followSchedules);
}
