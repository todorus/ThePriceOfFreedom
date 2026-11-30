using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Time.Models;

/// <summary>One named part of the day, such as morning or evening.</summary>
/// <param name="Id">The id writers reference in scripts.</param>
/// <param name="Name">The name the game displays.</param>
public sealed record DaySlot(DaySlotId Id, string Name) : IIdentifiable<DaySlotId>;
