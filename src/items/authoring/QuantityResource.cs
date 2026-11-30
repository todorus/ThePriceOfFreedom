#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using InteractiveFiction.Items.Models;

namespace InteractiveFiction.Items.Authoring;

/// <summary>
/// An amount of one item type in a starting inventory, e.g. 5 gold. Usually created inline in a character's or
/// location's <c>Inventory</c> list.
/// </summary>
[Tool]
[GlobalClass]
public partial class QuantityResource : Resource
{
    private ItemTypeResource? _item;
    private int _amount = 1;

    /// <summary>The item type. Drop an <see cref="ItemTypeResource"/> here.</summary>
    [ExportCategory("Quantity")]
    [Export]
    public ItemTypeResource? Item
    {
        get => _item;
        set
        {
            if (ReferenceEquals(_item, value))
                return;
            _item = value;
            EmitChanged();
        }
    }

    /// <summary>How many of the item type. Never negative.</summary>
    [Export(PropertyHint.Range, "0,999,1,or_greater")]
    public int Amount
    {
        get => _amount;
        set
        {
            value = Mathf.Max(0, value);
            if (_amount == value)
                return;
            _amount = value;
            EmitChanged();
        }
    }

    /// <summary>The runtime quantity, or <c>null</c> while no item type is assigned.</summary>
    public Quantity? ToQuantity() => Item is null ? null : new Quantity(new ItemTypeId(Item.Id ?? ""), Amount);

    /// <summary>
    /// The inventory these entries describe. Entries for the same item type add up; empty entries and zero amounts
    /// are skipped.
    /// </summary>
    public static Inventory ToInventory(IEnumerable<QuantityResource?> entries) =>
        Inventory.Of(entries.Select(entry => entry?.ToQuantity()).OfType<Quantity>());
}
