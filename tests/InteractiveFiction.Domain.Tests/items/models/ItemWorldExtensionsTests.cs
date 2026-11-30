using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.items.models;

public sealed class ItemWorldExtensionsTests
{
    /// <summary>The baker carries bread and gold; flour is stored at the bakery.</summary>
    private static readonly GameWorld Bakery = WorldOf(
            Day("morning"),
            [Place("bakery") with { Inventory = Stock(("flour", 10)) }],
            Resident("baker", "bakery") with { Inventory = Stock(("bread", 3), ("gold", 5)) })
        .WithItemTypes("flour", "bread", "gold");

    [Fact]
    public void Inventories_AreReadFromTheCharacterOrLocation()
    {
        Assert.Equal(5, Bakery.Get<Character>("baker").Inventory.AmountOf(Item("gold")));
        Assert.True(Bakery.Get<Location>("bakery").Inventory.Has(Item("flour")));
        Assert.False(Bakery.Get<Location>("bakery").Inventory.Has(Item("gold")));
    }

    [Fact]
    public void Get_ReturnsTheItemTypesDisplayName()
    {
        Assert.Equal("Bread", Bakery.Get<ItemType>("bread").Name);
        Assert.Throws<UnknownWorldIdException>(() => Bakery.Get<ItemType>("cake"));
    }

    [Fact]
    public void Validate_InventoriesOfKnownItemTypes_HaveNoWarnings()
    {
        Assert.Empty(Bakery.ValidateLocations());
        Assert.Empty(Bakery.ValidateCharacters());
    }

    [Fact]
    public void Validate_ReportsItemTypesMissingFromTheWorld()
    {
        var world = WorldOf(
                Day("morning"),
                [Place("bakery") with { Inventory = Stock(("flour", 10)) }],
                Resident("baker", "bakery") with { Inventory = Stock(("bread", 3), ("gold", 5)) })
            .WithItemTypes("bread");

        Assert.Equal([new UnknownItemType("location", "bakery", Item("flour"))], world.ValidateLocations());
        Assert.Equal([new UnknownItemType("character", "baker", Item("gold"))], world.ValidateCharacters());
    }

    [Fact]
    public void UnknownItemTypes_ChecksAnyInventoryAgainstTheWorld()
    {
        Assert.Equal(
            [new UnknownItemType("chest", "attic", Item("cake"))],
            Bakery.UnknownItemTypes("chest", "attic", Stock(("gold", 1), ("cake", 2))));
    }

    [Fact]
    public void UnknownItemTypes_InAWorldWithoutItemTypes_Throws()
    {
        var world = new GameWorld(typeof(Location));

        Assert.Throws<UnsupportedWorldTypeException>(() => world.UnknownItemTypes("chest", "attic", Stock(("gold", 1))));
    }

    [Fact]
    public void Warnings_DescribeTheInventoryProblemForTheDesigner()
    {
        Assert.Equal(
            "The character \"baker\" holds \"cake\", which is not one of the world's item types.",
            new UnknownItemType("character", "baker", Item("cake")).Message);
        Assert.Equal(
            "The location \"bakery\" has no item type for inventory entry 2; the entry is skipped.",
            new UnassignedInventoryEntry("location", "bakery", 2).Message);
    }
}
