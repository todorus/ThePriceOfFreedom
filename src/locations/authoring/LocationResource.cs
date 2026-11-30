#nullable enable

using System;
using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Items.Authoring;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Authoring;

/// <summary>A location the player can visit, authored as a <c>.tres</c>.</summary>
[Tool]
[GlobalClass]
public partial class LocationResource : Resource
{
    private string _id;
    private string _name = "";
    private Array<QuantityResource> _inventory = new();

    public LocationResource()
    {
        _id = Guid.NewGuid().ToString();
    }

    /// <summary>The id writers reference in scripts, e.g. <c>tavern</c>.</summary>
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

    /// <summary>The name the game displays, e.g. <c>The Prancing Goose</c>.</summary>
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

    /// <summary>
    /// What the location starts the game with: one entry per item type and amount. Entries for the same item type
    /// add up; empty entries are skipped.
    /// </summary>
    [ExportCategory("Inventory")]
    [Export]
    public Array<QuantityResource> Inventory
    {
        get => _inventory;
        set
        {
            _inventory = value ?? new();
            EmitChanged();
        }
    }

    public Location ToLocation()
    {
        var inventory = QuantityResource.ToInventory(Inventory);
        return new Location(new LocationId(Id ?? ""), Name ?? "") { Inventory = inventory };
    }
}
