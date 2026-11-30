using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Items.Models;

/// <summary>
/// Anything in the world that has an inventory, such as a character or a location. The items feature reaches
/// every inventory through this interface, so it never needs to know which features hold one.
/// </summary>
public interface IInventoryHolder : IIdentifiable
{
    Inventory Inventory { get; }

    /// <summary>This holder with <paramref name="inventory"/> in place of its own.</summary>
    IInventoryHolder WithInventory(Inventory inventory);
}
