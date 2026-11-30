using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Items.Models;

/// <summary>
/// What stories can do with items. A holder is any character, location or other inventory holder, by id. Every
/// function throws for an unknown holder or item type, which fails the read, so a typo in a script is found
/// rather than read as zero.
/// </summary>
/// <remarks>
/// <code>
/// EXTERNAL item_amount(holder, item)
/// EXTERNAL has_item(holder, item)
/// EXTERNAL item_name(item)
/// EXTERNAL give_item(holder, item, amount)
/// EXTERNAL take_item(holder, item, amount)
/// EXTERNAL move_item(from, to, item, amount)
/// </code>
/// </remarks>
public sealed class ItemStoryIntegration : IStoryIntegration
{
    public string Name => "items";

    public void Register(StoryRuntime runtime)
    {
        runtime.Query<string, string, int>("item_amount", (world, holder, item) =>
            world.InventoryOf(holder).AmountOf(Known(world, item)));
        runtime.Query<string, string, bool>("has_item", (world, holder, item) =>
            world.InventoryOf(holder).Has(Known(world, item)));
        runtime.Query<string, string>("item_name", (world, item) => world.ItemTypeOf(item).Name);

        runtime.Change<string, string, int>("give_item", (transaction, holder, item, amount) =>
        {
            var type = Known(transaction.World, item);
            return transaction.ChangeInventory(holder, inventory => inventory.Add(type, amount));
        });
        runtime.Change<string, string, int>("take_item", (transaction, holder, item, amount) =>
        {
            var type = Known(transaction.World, item);
            return transaction.ChangeInventory(holder, inventory => inventory.Remove(type, amount));
        });
        runtime.Change<string, string, string, int>("move_item", Move);
    }

    /// <summary>Moves <paramref name="amount"/>, or as many as <paramref name="from"/> holds if that is fewer.</summary>
    private static WorldTransaction Move(WorldTransaction transaction, string from, string to, string item, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        var type = Known(transaction.World, item);
        transaction.World.HolderOf(to);
        var moved = Math.Min(amount, transaction.World.InventoryOf(from).AmountOf(type));
        return transaction
            .ChangeInventory(from, inventory => inventory.Remove(type, moved))
            .ChangeInventory(to, inventory => inventory.Add(type, moved));
    }

    private static ItemTypeId Known(GameWorld world, string item) => world.ItemTypeOf(item).Id;
}
