#nullable enable

using System;
using System.Linq;
using Godot;
using InteractiveFiction.Time.Models;

namespace InteractiveFiction.Time.Authoring;

/// <summary>One named time slot of the day, authored as a <c>.tres</c>.</summary>
[Tool]
[GlobalClass]
public partial class DaySlotResource : Resource
{
    private string _id;
    private string _name = "";

    public DaySlotResource()
    {
        _id = Guid.NewGuid().ToString();
    }

    /// <summary>The id writers reference in scripts, e.g. <c>morning</c>.</summary>
    [ExportCategory("Identity")]
    [Export]
    public string Id
    {
        get => _id;
        set
        {
            if (_id == value)
                return;
            _id = value;
            EmitChanged();
        }
    }

    /// <summary>The name the game displays, e.g. <c>Morning</c>.</summary>
    [Export]
    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
                return;
            _name = value;
            EmitChanged();
        }
    }

    public DaySlot ToDaySlot() => new(new DaySlotId(Id ?? ""), Name ?? "");
}
