using System.Text.Json.Nodes;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.items.models;

public sealed class ItemSaveIntegrationTests
{
    private static readonly ItemSaveIntegration Integration = new();

    private static readonly GameWorld Start = WorldOf(
            Day("morning"),
            [Place("garage") with { Inventory = Stock(("key", 1)) }],
            Resident("courier", "garage") with { Inventory = Stock(("gold", 5)) })
        .WithItemTypes("gold", "key");

    [Fact]
    public void Save_KeepsEveryInventory_AnEmptyOneToo()
    {
        var world = Start.Set(Start.Get<Location>("garage") with { Inventory = Inventory.Empty });

        Assert.Equal("""{"garage":{},"courier":{"gold":5}}""", Integration.Save(world).ToJsonString());
    }

    [Fact]
    public void Load_PutsBackWhatEveryoneHeld()
    {
        var saved = Start
            .Set(Start.Get<Location>("garage") with { Inventory = Inventory.Empty })
            .Set(Start.Get<Character>("courier") with { Inventory = Stock(("gold", 2), ("key", 1)) });

        var loaded = Integration.Load(new WorldTransaction(Start, 0), Integration.Save(saved));

        Assert.Empty(loaded.Warnings);
        Assert.Equal(Inventory.Empty, loaded.Transaction.World.InventoryOf("garage"));
        Assert.Equal(Stock(("gold", 2), ("key", 1)), loaded.Transaction.World.InventoryOf("courier"));
    }

    [Fact]
    public void Load_SkipsUnknownHoldersItemTypesAndBadAmounts()
    {
        var section = JsonNode.Parse("""{"ghost":{"gold":1},"courier":{"gold":3,"gem":1,"key":-1}}""")!.AsObject();

        var loaded = Integration.Load(new WorldTransaction(Start, 0), section);

        Assert.Equal(3, loaded.Warnings.Count);
        Assert.Equal(Stock(("gold", 3)), loaded.Transaction.World.InventoryOf("courier"));
    }
}
