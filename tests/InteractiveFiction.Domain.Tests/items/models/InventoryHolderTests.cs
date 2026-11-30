using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.items.models;

public sealed class InventoryHolderTests
{
    private static readonly GameWorld Bakery = WorldOf(
            Day("morning"),
            [Place("bakery") with { Inventory = Stock(("flour", 10)) }],
            Resident("baker", "bakery") with { Inventory = Stock(("gold", 5)) })
        .WithItemTypes("flour", "gold");

    [Fact]
    public void HolderTypes_AreTheWorldTypesWithAnInventory()
    {
        Assert.Equal([typeof(Location), typeof(Character)], Bakery.HolderTypes());
    }

    [Fact]
    public void InventoryOf_FindsCharactersAndLocationsById()
    {
        Assert.Equal(5, Bakery.InventoryOf("baker").AmountOf(Item("gold")));
        Assert.Equal(10, Bakery.InventoryOf("bakery").AmountOf(Item("flour")));
        var unknown = Assert.Throws<UnknownWorldIdException>(() => Bakery.InventoryOf("oven"));
        Assert.Equal(typeof(IInventoryHolder), unknown.Type);
    }

    [Fact]
    public void ChangeInventory_ReplacesTheHolderInTheTransaction()
    {
        var transaction = new WorldTransaction(Bakery, 0)
            .ChangeInventory("baker", inventory => inventory.Add(Item("gold"), 2));

        Assert.Equal(7, transaction.World.Get<Character>("baker").Inventory.AmountOf(Item("gold")));
        Assert.Equal(
            [Bakery.Get<Character>("baker") with { Inventory = Stock(("gold", 7)) }],
            transaction.Changes);
    }

    [Fact]
    public void AHolderIdUsedByTwoTypes_IsAmbiguous()
    {
        var world = Bakery.Set(Place("baker"));

        var exception = Assert.Throws<AmbiguousInventoryHolderException>(() => world.InventoryOf("baker"));
        Assert.Equal("baker", exception.Id);
        Assert.Equal(
            [new AmbiguousInventoryHolder("baker", ["Location", "Character"])],
            world.ValidateInventoryHolders());
        Assert.Empty(Bakery.ValidateInventoryHolders());
    }

    [Fact]
    public void AmbiguousInventoryHolder_DescribesTheProblemForTheDesigner()
    {
        Assert.Equal(
            "The id \"baker\" is used by a Location and a Character; stories cannot tell their inventories apart.",
            new AmbiguousInventoryHolder("baker", ["Location", "Character"]).Message);
    }
}
