using System.Collections.Immutable;

namespace InteractiveFiction.Time.Models;

/// <summary>
/// The ordered time slots that make up every day. The number of slots is up to the designer; a slot's position
/// in <see cref="Slots"/> is its index, which is also the index into a character's schedule.
/// </summary>
/// <remarks>
/// The world's time (<c>GameWorld.Now</c>) counts slots: every step moves on one slot, and after the last slot of a
/// day comes the first of the next. <see cref="SlotAt"/> and <see cref="DayAt"/> turn a time into the slot and the day.
/// </remarks>
public sealed record DayConfiguration(ImmutableList<DaySlot> Slots)
{
    /// <summary>A day without slots, for when none is configured.</summary>
    public static readonly DayConfiguration Empty = new(ImmutableList<DaySlot>.Empty);

    public int Count => Slots.Count;

    /// <summary>The index of the slot at <paramref name="time"/>: the time modulo the number of slots.</summary>
    /// <exception cref="InvalidOperationException">The day has no slots.</exception>
    public int IndexAt(uint time) => (int)(time % (uint)RequireSlots());

    /// <summary>The slot at <paramref name="time"/>.</summary>
    /// <exception cref="InvalidOperationException">The day has no slots.</exception>
    public DaySlot SlotAt(uint time) => Slots[IndexAt(time)];

    /// <summary>Which day <paramref name="time"/> falls on, counting from day 0.</summary>
    /// <exception cref="InvalidOperationException">The day has no slots.</exception>
    public uint DayAt(uint time) => time / (uint)RequireSlots();

    private int RequireSlots() =>
        Count > 0 ? Count : throw new InvalidOperationException("The day has no time slots, so time has no slot or day.");

    /// <summary>The index of the first slot with this id, or <c>null</c> if the day has no such slot.</summary>
    public int? IndexOf(DaySlotId id)
    {
        var index = Slots.FindIndex(slot => slot.Id == id);
        return index < 0 ? null : index;
    }

    /// <summary>The first slot with this id, or <c>null</c> if the day has no such slot.</summary>
    public DaySlot? Find(DaySlotId id) => Slots.Find(slot => slot.Id == id);
}
