using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Time.Models;

/// <summary>
/// What stories can do with the clock. The world only counts time (<c>GameWorld.Now</c>). This integration is
/// given the day and turns that count into the current time slot (the time modulo the number of slots) and the day
/// number, so the world never needs to know about the day. Every function fails the read when the day has no slots.
/// </summary>
/// <remarks>
/// <code>
/// EXTERNAL current_slot()
/// EXTERNAL current_day()
/// EXTERNAL advance_time(slots)
/// </code>
/// </remarks>
public sealed class ClockStoryIntegration : IStoryIntegration
{
    private readonly DayConfiguration _day;

    /// <param name="day">The day to read the time with: the same one the game world holds.</param>
    public ClockStoryIntegration(DayConfiguration day)
    {
        ArgumentNullException.ThrowIfNull(day);

        _day = day;
    }

    public string Name => "clock";

    public void Register(StoryRuntime runtime)
    {
        // The id of the slot it is now.
        runtime.Query("current_slot", world => _day.SlotAt(world.Now).Id.Value);

        // Which day it is, counting from day 0.
        runtime.Query("current_day", world => checked((int)_day.DayAt(world.Now)));

        // Moves time on by this many slots, wrapping into the next day. A negative count moves back, but never
        // before the very first slot.
        runtime.Change<int>("advance_time", (transaction, slots) =>
        {
            _day.IndexAt(transaction.World.Now);
            return transaction.AdvanceTime(slots);
        });
    }
}
