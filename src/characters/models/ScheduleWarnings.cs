using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Characters.Models;

/// <summary>The character's schedule is empty, so they are never anywhere.</summary>
public sealed record EmptySchedule(CharacterId Character) : WorldWarning
{
    public override string Message => $"Character \"{Character}\" has an empty schedule and is never anywhere.";
}

/// <summary>The schedule has fewer entries than the day has slots; its last entry is used for the rest.</summary>
public sealed record ScheduleTooShort(CharacterId Character, int Scheduled, int Slots) : WorldWarning
{
    public override string Message =>
        $"Character \"{Character}\" has {Scheduled} schedule entries for {Slots} time slots; " +
        "the last entry is used for the remaining slots.";
}

/// <summary>The schedule has more entries than the day has slots; the extra entries are never used.</summary>
public sealed record ScheduleTooLong(CharacterId Character, int Scheduled, int Slots) : WorldWarning
{
    public override string Message =>
        $"Character \"{Character}\" has {Scheduled} schedule entries for {Slots} time slots; " +
        "the extra entries are never used.";
}

/// <summary>A schedule entry has no location, so the character is nowhere during that slot.</summary>
public sealed record UnassignedScheduleEntry(CharacterId Character, int SlotIndex) : WorldWarning
{
    public override string Message =>
        $"Character \"{Character}\" has no location for schedule entry {SlotIndex} and is nowhere during it.";
}

/// <summary>A schedule entry points at a location that is not part of the world.</summary>
public sealed record UnknownLocation(CharacterId Character, int SlotIndex, LocationId Location) : WorldWarning
{
    public override string Message =>
        $"Character \"{Character}\" is scheduled at \"{Location}\" (entry {SlotIndex}), " +
        "which is not one of the world's locations.";
}
