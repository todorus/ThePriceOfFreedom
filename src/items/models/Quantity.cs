namespace InteractiveFiction.Items.Models;

/// <summary>An amount of one item type, e.g. 5 gold.</summary>
/// <param name="Item">The item type.</param>
/// <param name="Amount">How many of it.</param>
public sealed record Quantity(ItemTypeId Item, int Amount)
{
    public override string ToString() => $"{Amount} {Item}";
}
