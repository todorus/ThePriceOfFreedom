using System.Collections.Immutable;

namespace InteractiveFiction.Items.Models;

/// <summary>
/// What a character or location holds: a list of quantities. Every operation returns a new inventory and keeps
/// the list tidy: at most one quantity per item type, never an amount of zero, in the order item types were
/// first added. Amounts are never negative: asking for a negative amount throws, and removing more than is held
/// stops at zero.
/// </summary>
public sealed record Inventory
{
    public static readonly Inventory Empty = new(ImmutableList<Quantity>.Empty);

    private Inventory(ImmutableList<Quantity> quantities)
    {
        Quantities = quantities;
    }

    /// <summary>Every item type held, with its amount, in the order they were first added.</summary>
    public ImmutableList<Quantity> Quantities { get; }

    /// <summary>An inventory holding these quantities. Repeated item types add up; zero amounts are dropped.</summary>
    public static Inventory Of(IEnumerable<Quantity> quantities) =>
        quantities.Aggregate(Empty, (inventory, quantity) => inventory.Add(quantity.Item, quantity.Amount));

    /// <summary>How many of the item type this inventory holds; 0 if none.</summary>
    public int AmountOf(ItemTypeId item) => Quantities.Find(quantity => quantity.Item == item)?.Amount ?? 0;

    /// <summary>Whether this inventory holds at least one of the item type.</summary>
    public bool Has(ItemTypeId item) => AmountOf(item) > 0;

    /// <summary>Holds exactly <paramref name="amount"/> of the item type from now on; 0 removes it.</summary>
    public Inventory Set(ItemTypeId item, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        var index = Quantities.FindIndex(quantity => quantity.Item == item);
        if (index < 0)
            return amount == 0 ? this : new Inventory(Quantities.Add(new Quantity(item, amount)));

        if (amount == 0)
            return new Inventory(Quantities.RemoveAt(index));

        return Quantities[index].Amount == amount
            ? this
            : new Inventory(Quantities.SetItem(index, new Quantity(item, amount)));
    }

    /// <summary>Adds <paramref name="amount"/> of the item type to what is already held.</summary>
    public Inventory Add(ItemTypeId item, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        return Set(item, checked(AmountOf(item) + amount));
    }

    /// <summary>
    /// Takes away <paramref name="amount"/> of the item type. Removing more than is held leaves none, rather than
    /// failing.
    /// </summary>
    public Inventory Remove(ItemTypeId item, int amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        return Set(item, Math.Max(0, AmountOf(item) - amount));
    }

    public bool Equals(Inventory? other) =>
        other is not null && Quantities.SequenceEqual(other.Quantities);

    public override int GetHashCode() =>
        Quantities.Aggregate(0, (hash, quantity) => HashCode.Combine(hash, quantity));

    public override string ToString() => $"[{string.Join(", ", Quantities)}]";
}
