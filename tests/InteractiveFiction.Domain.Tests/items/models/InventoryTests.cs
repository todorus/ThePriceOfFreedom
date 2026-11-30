using InteractiveFiction.Items.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.items.models;

public sealed class InventoryTests
{
    [Fact]
    public void Empty_HoldsNothing()
    {
        Assert.Empty(Inventory.Empty.Quantities);
        Assert.Equal(0, Inventory.Empty.AmountOf(Item("gold")));
        Assert.False(Inventory.Empty.Has(Item("gold")));
    }

    [Fact]
    public void Add_ANewItemType_HoldsThatAmount()
    {
        var inventory = Inventory.Empty.Add(Item("gold"), 5);

        Assert.Equal(5, inventory.AmountOf(Item("gold")));
        Assert.True(inventory.Has(Item("gold")));
        Assert.Equal([new Quantity(Item("gold"), 5)], inventory.Quantities);
    }

    [Fact]
    public void Add_AnItemTypeAlreadyHeld_AddsToItInPlace()
    {
        var inventory = Stock(("gold", 5), ("apple", 2)).Add(Item("gold"), 3);

        Assert.Equal([new Quantity(Item("gold"), 8), new Quantity(Item("apple"), 2)], inventory.Quantities);
    }

    [Fact]
    public void Add_Zero_ChangesNothing()
    {
        Assert.Empty(Inventory.Empty.Add(Item("gold"), 0).Quantities);
        Assert.Equal(Stock(("gold", 5)), Stock(("gold", 5)).Add(Item("gold"), 0));
    }

    [Fact]
    public void Add_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Stock(("gold", 5)).Add(Item("gold"), -1));
    }

    [Fact]
    public void Set_ReplacesTheAmountAndKeepsItsPosition()
    {
        var inventory = Stock(("gold", 5), ("apple", 2)).Set(Item("gold"), 1);

        Assert.Equal([new Quantity(Item("gold"), 1), new Quantity(Item("apple"), 2)], inventory.Quantities);
    }

    [Fact]
    public void Set_ANewItemType_AddsItAtTheEnd()
    {
        var inventory = Stock(("gold", 5)).Set(Item("apple"), 2);

        Assert.Equal([new Quantity(Item("gold"), 5), new Quantity(Item("apple"), 2)], inventory.Quantities);
    }

    [Fact]
    public void Set_Zero_RemovesTheItemType()
    {
        var inventory = Stock(("gold", 5), ("apple", 2)).Set(Item("gold"), 0);

        Assert.False(inventory.Has(Item("gold")));
        Assert.Equal([new Quantity(Item("apple"), 2)], inventory.Quantities);
    }

    [Fact]
    public void Set_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Inventory.Empty.Set(Item("gold"), -1));
    }

    [Fact]
    public void Remove_PartOfTheAmount_LeavesTheRest()
    {
        var inventory = Stock(("gold", 5)).Remove(Item("gold"), 2);

        Assert.Equal(3, inventory.AmountOf(Item("gold")));
    }

    [Fact]
    public void Remove_ExactlyTheAmountHeld_RemovesTheItemType()
    {
        var inventory = Stock(("gold", 5), ("apple", 2)).Remove(Item("gold"), 5);

        Assert.False(inventory.Has(Item("gold")));
        Assert.Equal([new Quantity(Item("apple"), 2)], inventory.Quantities);
    }

    [Fact]
    public void Remove_MoreThanHeld_StopsAtZero()
    {
        var inventory = Stock(("gold", 3)).Remove(Item("gold"), 5);

        Assert.Equal(0, inventory.AmountOf(Item("gold")));
        Assert.Empty(inventory.Quantities);
    }

    [Fact]
    public void Remove_AnItemTypeNotHeld_ChangesNothing()
    {
        Assert.Equal(Stock(("gold", 3)), Stock(("gold", 3)).Remove(Item("apple"), 1));
    }

    [Fact]
    public void Remove_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Stock(("gold", 3)).Remove(Item("gold"), -1));
    }

    [Fact]
    public void Operations_NeverChangeTheOriginal()
    {
        var original = Stock(("gold", 5));

        original.Add(Item("gold"), 1);
        original.Set(Item("apple"), 2);
        original.Remove(Item("gold"), 5);

        Assert.Equal([new Quantity(Item("gold"), 5)], original.Quantities);
    }

    [Fact]
    public void Of_RepeatedItemTypesAddUpAndZeroAmountsAreDropped()
    {
        var inventory = Inventory.Of(
        [
            new Quantity(Item("gold"), 2),
            new Quantity(Item("apple"), 0),
            new Quantity(Item("key"), 1),
            new Quantity(Item("gold"), 3),
        ]);

        Assert.Equal([new Quantity(Item("gold"), 5), new Quantity(Item("key"), 1)], inventory.Quantities);
    }

    [Fact]
    public void Of_NegativeAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Inventory.Of([new Quantity(Item("gold"), -1)]));
    }

    [Fact]
    public void Equality_ComparesTheQuantities()
    {
        Assert.Equal(Stock(("gold", 5), ("apple", 2)), Stock(("gold", 5)).Add(Item("apple"), 2));
        Assert.Equal(Stock(("gold", 5)).GetHashCode(), Stock(("gold", 2)).Add(Item("gold"), 3).GetHashCode());
        Assert.NotEqual(Stock(("gold", 5)), Stock(("gold", 4)));
        Assert.Equal(Inventory.Empty, Stock(("gold", 1)).Remove(Item("gold"), 1));
    }

    [Fact]
    public void ToString_ListsTheQuantities()
    {
        Assert.Equal("[5 gold, 2 apple]", Stock(("gold", 5), ("apple", 2)).ToString());
    }

    [Fact]
    public void CharactersAndLocations_StartWithAnEmptyInventory()
    {
        Assert.Equal(Inventory.Empty, Character("baker", "home").Inventory);
        Assert.Equal(Inventory.Empty, Place("home").Inventory);
    }

    [Fact]
    public void CharactersAndLocations_CarryTheirOwnInventory()
    {
        var baker = Character("baker", "home") with { Inventory = Stock(("bread", 3)) };
        var bakery = Place("bakery") with { Inventory = Stock(("flour", 10)) };

        var sold = baker with { Inventory = baker.Inventory.Remove(Item("bread"), 1) };

        Assert.Equal(2, sold.Inventory.AmountOf(Item("bread")));
        Assert.Equal(3, baker.Inventory.AmountOf(Item("bread")));
        Assert.True(bakery.Inventory.Has(Item("flour")));
    }
}
