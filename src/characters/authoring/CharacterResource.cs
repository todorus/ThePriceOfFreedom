#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Authoring;
using InteractiveFiction.Locations.Authoring;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Characters.Authoring;

/// <summary>A character, where they start and their daily schedule, authored as a <c>.tres</c>.</summary>
[Tool]
[GlobalClass]
public partial class CharacterResource : Resource
{
    private string _id;
    private string _name = "";
    private CharacterRepresentationResource? _representation;
    private int _order;
    private LocationResource? _startLocation;
    private Array<LocationResource> _schedule = new();
    private Array<QuantityResource> _inventory = new();
    private Array<AudioBarkResource> _barks = new();

    public CharacterResource()
    {
        _id = Guid.NewGuid().ToString();
    }

    /// <summary>The id writers reference in scripts, e.g. <c>innkeeper</c>.</summary>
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

    /// <summary>The name the game displays, e.g. <c>Marta the Innkeeper</c>.</summary>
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

    /// <summary>How the character looks: their head on the map and their full sprite in conversations.
    /// Presentation data; never copied into the domain character.</summary>
    [ExportCategory("Appearance")]
    [Export]
    public CharacterRepresentationResource? Representation
    {
        get => _representation;
        set
        {
            if (ReferenceEquals(_representation, value))
                return;
            _representation = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// Where the character stands in a row of characters, such as a conversation's cast: lower stands further left,
    /// higher further right. Characters with the same order stand in the order they joined. Leave it at 0 for a
    /// character with no fixed side; give a negative order to keep one to the left, a positive one to the right.
    /// </summary>
    [Export]
    public int Order
    {
        get => _order;
        set
        {
            if (_order == value)
                return;
            _order = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// Where the character is when the game starts, until a story moves them. Leave it empty for nowhere. Only used
    /// when characters do not follow schedules (see the world's gameplay settings).
    /// </summary>
    [ExportCategory("Location")]
    [Export]
    public LocationResource? StartLocation
    {
        get => _startLocation;
        set
        {
            if (ReferenceEquals(_startLocation, value))
                return;
            _startLocation = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// One location per time slot, in the order of the day configuration: entry 0 is the first slot. Repeat a
    /// location to stay there for several slots. A schedule shorter than the day keeps its last location for
    /// the remaining slots; an empty entry means the character is nowhere during that slot. Only used when
    /// characters follow schedules (see the world's gameplay settings).
    /// </summary>
    [ExportCategory("Schedule")]
    [Export]
    public Array<LocationResource> Schedule
    {
        get => _schedule;
        set
        {
            _schedule = value ?? new();
            EmitChanged();
        }
    }

    /// <summary>
    /// What the character starts the game with: one entry per item type and amount. Entries for the same item type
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

    /// <summary>
    /// The short voice lines stories play with the character's lines, each by the id writers give it in a
    /// <c>#bark: &lt;id&gt;</c> or <c>#bark: &lt;id&gt;-&lt;variation&gt;</c> tag. Barks can be shared: every character
    /// has the placeholder library in <c>content/characters/_general/barks/</c>. Presentation data, like <see cref="Representation"/>; never copied into the domain
    /// character. Empty entries are skipped.
    /// </summary>
    [ExportCategory("Voice")]
    [Export]
    public Array<AudioBarkResource> Barks
    {
        get => _barks;
        set
        {
            _barks = value ?? new();
            EmitChanged();
        }
    }

    /// <summary>
    /// The bark with this id, matched without regard to capitalisation, as writers' ids are; an exact match wins.
    /// <c>null</c> if the character has none.
    /// </summary>
    public AudioBarkResource? GetBark(string id)
    {
        AudioBarkResource? caseless = null;
        foreach (var bark in Barks)
        {
            if (bark is null)
                continue;
            if (bark.Id == id)
                return bark;
            if (caseless is null && string.Equals(bark.Id, id, StringComparison.OrdinalIgnoreCase))
                caseless = bark;
        }
        return caseless;
    }

    public Character ToCharacter()
    {
        // Empty entries stay in place: dropping one would shift every later slot.
        var schedule = Schedule
            .Select(location => location is null ? (LocationId?)null : new LocationId(location.Id ?? ""))
            .ToImmutableList();
        var inventory = QuantityResource.ToInventory(Inventory);
        var start = StartLocation is null ? (LocationId?)null : new LocationId(StartLocation.Id ?? "");
        return new Character(new CharacterId(Id ?? ""), Name ?? "", schedule) { Location = start, Inventory = inventory, Order = Order };
    }
}
