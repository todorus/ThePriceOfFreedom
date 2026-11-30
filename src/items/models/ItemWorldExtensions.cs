using System.Collections.Immutable;
using InteractiveFiction.World.Models;

namespace InteractiveFiction.Items.Models;

/// <summary>
/// What the items feature reads from the <see cref="GameWorld"/>. The world must hold <see cref="ItemType"/>.
/// Inventories are found through <see cref="IInventoryHolder"/>: every type the world holds that implements it is
/// a holder, so the items feature never names the features that hold inventories.
/// </summary>
public static class ItemWorldExtensions
{
    /// <summary>The types of the world that hold inventories, in the order the world was built with.</summary>
    public static ImmutableList<Type> HolderTypes(this GameWorld world) =>
        world.Types.Where(type => typeof(IInventoryHolder).IsAssignableFrom(type)).ToImmutableList();

    /// <summary>The character, location or other holder with this id, as writers name it in scripts.</summary>
    /// <exception cref="UnknownWorldIdException">No holder has this id.</exception>
    /// <exception cref="AmbiguousInventoryHolderException">Holders of several types share this id.</exception>
    public static IInventoryHolder HolderOf(this GameWorld world, string holderId)
    {
        var types = world.HolderTypes().Where(type => world.Contains(type, holderId)).ToList();
        return types.Count switch
        {
            0 => throw new UnknownWorldIdException(typeof(IInventoryHolder), holderId),
            1 => (IInventoryHolder)world.Get(types[0], holderId),
            _ => throw new AmbiguousInventoryHolderException(holderId, types),
        };
    }

    /// <summary>The inventory of the holder with this id.</summary>
    /// <inheritdoc cref="HolderOf" path="/exception"/>
    public static Inventory InventoryOf(this GameWorld world, string holderId) => world.HolderOf(holderId).Inventory;

    /// <summary>The transaction with <paramref name="change"/> applied to the inventory of the holder with this id.</summary>
    /// <inheritdoc cref="HolderOf" path="/exception"/>
    public static WorldTransaction ChangeInventory(
        this WorldTransaction transaction, string holderId, Func<Inventory, Inventory> change)
    {
        var holder = transaction.World.HolderOf(holderId);
        return transaction.Set(holder.WithInventory(change(holder.Inventory)));
    }

    /// <summary>The item type with this id.</summary>
    /// <exception cref="UnknownWorldIdException">The world has no item type with this id.</exception>
    public static ItemType ItemTypeOf(this GameWorld world, string itemId) => world.Get<ItemType>(itemId);

    /// <summary>A warning for every id that holders of several types share, since scripts could not tell them apart.</summary>
    public static IEnumerable<WorldWarning> ValidateInventoryHolders(this GameWorld world)
    {
        var types = world.HolderTypes();
        return types
            .SelectMany(type => world.GetAll(type).Select(holder => (holder.Id, Type: type)))
            .GroupBy(holder => holder.Id)
            .Where(group => group.Select(holder => holder.Type).Distinct().Count() > 1)
            .Select(group => new AmbiguousInventoryHolder(group.Key, group.Select(holder => holder.Type.Name).Distinct().ToImmutableList()))
            .ToList();
    }

    /// <summary>
    /// A warning for every item type the inventory holds that is not one of the world's item types. Features
    /// whose models hold an inventory call this from their own validation.
    /// </summary>
    /// <param name="holder">What holds the inventory, as the designer calls it, e.g. <c>character</c>.</param>
    /// <param name="holderId">The id of what holds it.</param>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <see cref="ItemType"/>.</exception>
    public static IEnumerable<WorldWarning> UnknownItemTypes(
        this GameWorld world, string holder, string holderId, Inventory inventory) =>
        inventory.Quantities
            .Where(quantity => !world.Contains<ItemType>(quantity.Item.Value))
            .Select(quantity => new UnknownItemType(holder, holderId, quantity.Item))
            .ToList();
}

/// <summary>
/// A character's or location's inventory holds an item type that is not part of the world. The amount still
/// counts, but writers cannot look up its name.
/// </summary>
/// <param name="Holder">What holds it: <c>character</c> or <c>location</c>.</param>
public sealed record UnknownItemType(string Holder, string HolderId, ItemTypeId Item) : WorldWarning
{
    public override string Message =>
        $"The {Holder} \"{HolderId}\" holds \"{Item}\", which is not one of the world's item types.";
}

/// <summary>An authored inventory entry has no item type, so it is skipped.</summary>
/// <param name="Holder">What holds it: <c>character</c> or <c>location</c>.</param>
public sealed record UnassignedInventoryEntry(string Holder, string HolderId, int Index) : WorldWarning
{
    public override string Message =>
        $"The {Holder} \"{HolderId}\" has no item type for inventory entry {Index}; the entry is skipped.";
}

/// <summary>
/// Holders of several types, such as a character and a location, share an id. Scripts name holders by id only, so
/// their inventories cannot be used from a story.
/// </summary>
public sealed record AmbiguousInventoryHolder(string Id, ImmutableList<string> Kinds) : WorldWarning
{
    public override string Message =>
        $"The id \"{Id}\" is used by a {string.Join(" and a ", Kinds)}; stories cannot tell their inventories apart.";

    public bool Equals(AmbiguousInventoryHolder? other) =>
        other is not null && Id == other.Id && Kinds.SequenceEqual(other.Kinds);

    public override int GetHashCode() => HashCode.Combine(Id, Kinds.Count);
}

/// <summary>Thrown when holders of several types share the id a script asked for.</summary>
public sealed class AmbiguousInventoryHolderException : InvalidOperationException
{
    public AmbiguousInventoryHolderException(string id, IEnumerable<Type> types)
        : base($"More than one inventory holder has the id \"{id}\": {string.Join(", ", types.Select(type => type.Name))}.")
    {
        Id = id;
    }

    public string Id { get; }
}
