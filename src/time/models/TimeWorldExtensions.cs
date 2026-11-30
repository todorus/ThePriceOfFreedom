using InteractiveFiction.World.Models;

namespace InteractiveFiction.Time.Models;

/// <summary>What the time feature reads from the <see cref="GameWorld"/>. The world must hold <see cref="DaySlot"/>.</summary>
public static class TimeWorldExtensions
{
    /// <summary>The day: every slot of the world, in the order they were set.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="DaySlot"/>.</exception>
    public static DayConfiguration Day(this GameWorld world) => new(world.GetAll<DaySlot>());

    /// <summary>The time slot configuration mistakes the designer should know about.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="DaySlot"/>.</exception>
    public static IEnumerable<WorldWarning> ValidateDay(this GameWorld world) =>
        world.Day().Count == 0 ? [new NoDaySlots()] : [];
}

/// <summary>The day has no time slots, so no character is anywhere.</summary>
public sealed record NoDaySlots : WorldWarning
{
    public override string Message => "The day configuration has no time slots.";
}
