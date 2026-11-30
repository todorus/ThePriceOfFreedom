#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Time.Models;

namespace InteractiveFiction.Time.Authoring;

/// <summary>The time slots of the day, in order. The number of slots is up to the designer.</summary>
[Tool]
[GlobalClass]
public partial class DayConfigurationResource : Resource
{
    private Array<DaySlotResource> _slots = new();

    /// <summary>The slots, from the first of the day to the last. Empty entries are skipped.</summary>
    [ExportCategory("Slots")]
    [Export]
    public Array<DaySlotResource> Slots
    {
        get => _slots;
        set
        {
            _slots = value ?? new();
            EmitChanged();
        }
    }

    public DayConfiguration ToDayConfiguration()
    {
        var slots = Slots
            .Where(slot => slot is not null)
            .Select(slot => slot.ToDaySlot())
            .ToImmutableList();
        return new DayConfiguration(slots);
    }
}
