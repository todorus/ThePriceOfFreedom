using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Items.Models;

namespace InteractiveFiction.Locations.Models;

/// <summary>A place the player can visit and characters can be at.</summary>
/// <param name="Id">The id writers reference in scripts.</param>
/// <param name="Name">The name the game displays.</param>
public sealed record Location(LocationId Id, string Name) : IIdentifiable<LocationId>, IInventoryHolder
{
    /// <summary>What lies at the location. Empty unless the designer placed starting items there.</summary>
    public Inventory Inventory { get; init; } = Inventory.Empty;

    IInventoryHolder IInventoryHolder.WithInventory(Inventory inventory) => this with { Inventory = inventory };
}
