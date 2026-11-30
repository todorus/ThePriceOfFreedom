using System.Collections.Immutable;
using System.Text.Json.Nodes;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Items.Models;

/// <summary>
/// Keeps every inventory in a save game: the section <c>items</c> holds, per holder id, each item type id held with its
/// amount, such as <c>{"hero": {"gold": 2}}</c>. Every holder is written, an empty one too, so a holder that gave away
/// what the designer gave them is empty again when the save is loaded. Holders are found as the story's functions
/// find them (<see cref="ItemWorldExtensions.HolderOf"/>), so the items feature never names the features that hold
/// inventories.
/// </summary>
public sealed class ItemSaveIntegration : IWorldSaveIntegration
{
    public string Name => "items";

    public JsonObject Save(GameWorld world)
    {
        var section = new JsonObject();
        foreach (var type in world.HolderTypes())
        foreach (var holder in world.GetAll(type).Cast<IInventoryHolder>())
        {
            var inventory = new JsonObject();
            foreach (var quantity in holder.Inventory.Quantities)
                inventory[quantity.Item.Value] = quantity.Amount;
            section[holder.Id] = inventory;
        }

        return section;
    }

    public WorldSaveLoaded Load(WorldTransaction transaction, JsonObject section)
    {
        var warnings = ImmutableList.CreateBuilder<string>();
        foreach (var (holderId, node) in section)
        {
            if (node is not JsonObject saved)
            {
                warnings.Add($"The inventory of '{holderId}' is not a list of items; it keeps what it starts with.");
                continue;
            }

            IInventoryHolder holder;
            try
            {
                holder = transaction.World.HolderOf(holderId);
            }
            catch (Exception exception) when (exception is UnknownWorldIdException or AmbiguousInventoryHolderException)
            {
                warnings.Add($"The inventory of '{holderId}' is skipped: {exception.Message}");
                continue;
            }

            var inventory = Inventory.Empty;
            foreach (var (itemId, amountNode) in saved)
            {
                if (amountNode is not JsonValue value || !value.TryGetValue<int>(out var amount) || amount < 0)
                    warnings.Add($"'{holderId}' holds '{itemId}' in an amount that is not a whole number of 0 or more; it is skipped.");
                else if (transaction.World.Holds<ItemType>() && !transaction.World.Contains<ItemType>(itemId))
                    warnings.Add($"'{holderId}' held '{itemId}', which is no item type any more; it is skipped.");
                else
                    inventory = inventory.Add(new ItemTypeId(itemId), amount);
            }

            if (!inventory.Equals(holder.Inventory))
                transaction = transaction.Set(holder.WithInventory(inventory));
        }

        return new WorldSaveLoaded(transaction, warnings.ToImmutable());
    }
}
