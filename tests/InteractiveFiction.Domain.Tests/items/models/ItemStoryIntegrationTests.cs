using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.items.models;

public sealed class ItemStoryIntegrationTests
{
    private const string Externals = """
        EXTERNAL item_amount(holder, item)
        EXTERNAL has_item(holder, item)
        EXTERNAL item_name(item)
        EXTERNAL give_item(holder, item, amount)
        EXTERNAL take_item(holder, item, amount)
        EXTERNAL move_item(from, to, item, amount)

        """;

    private static readonly GameWorld Bakery = WorldOf(
            Day("morning"),
            [Place("bakery") with { Inventory = Stock(("bread", 4)) }],
            Resident("baker", "bakery") with { Inventory = Stock(("gold", 5)) })
        .WithItemTypes("bread", "gold");

    private static StoryRuntime Story(string body)
    {
        var runtime = Runtime(Externals + body);
        new ItemStoryIntegration().Register(runtime);
        return runtime;
    }

    private static StoryRead ReadOnce(string body) => Story(body).Read(Bakery, 0);

    [Fact]
    public void Register_BindsEveryItemFunction()
    {
        var runtime = Story("{item_amount(\"baker\", \"gold\")} {has_item(\"baker\", \"gold\")} {item_name(\"gold\")}\n" +
                            "~ give_item(\"baker\", \"gold\", 1)\n~ take_item(\"baker\", \"gold\", 1)\n" +
                            "~ move_item(\"baker\", \"bakery\", \"gold\", 1)\n");

        Assert.Empty(runtime.MissingBindings);
    }

    [Fact]
    public void Queries_ReadInventoriesAndNames()
    {
        var read = ReadOnce("""
            {item_amount("baker", "gold")} gold, bread at the bakery: {has_item("bakery", "bread")}, gold there: {has_item("bakery", "gold")}, {item_name("bread")}.
            """);

        Assert.Equal("5 gold, bread at the bakery: true, gold there: false, Bread.", read.Text);
    }

    [Fact]
    public void HasItem_WorksAsAnInkCondition()
    {
        var read = ReadOnce("""{has_item("baker", "bread"): The baker has bread.|The baker has none.}""");

        Assert.Equal("The baker has none.", read.Text);
    }

    [Fact]
    public void GiveAndTake_ChangeTheInventoryWithinTheRead()
    {
        var read = ReadOnce("""
            ~ give_item("baker", "bread", 2)
            ~ take_item("baker", "gold", 7)
            Bread {item_amount("baker", "bread")}, gold {item_amount("baker", "gold")}.
            """);

        Assert.Equal("Bread 2, gold 0.", read.Text);
        Assert.Equal(
            [Bakery.Get<Character>("baker") with { Inventory = Stock(("bread", 2)) }],
            read.Transaction.Changes);
        Assert.Equal(
            ["give_item(\"baker\", \"bread\", 2)", "take_item(\"baker\", \"gold\", 7)"],
            read.Transaction.Calls);
    }

    [Fact]
    public void Move_TakesFromOneHolderAndGivesToTheOther_NoMoreThanIsHeld()
    {
        var read = ReadOnce("""
            ~ move_item("bakery", "baker", "bread", 10)
            Baker {item_amount("baker", "bread")}, bakery {item_amount("bakery", "bread")}.
            """);

        Assert.Equal("Baker 4, bakery 0.", read.Text);
        Assert.Equal(
            [Bakery.Get<Location>("bakery") with { Inventory = Inventory.Empty },
             Bakery.Get<Character>("baker") with { Inventory = Stock(("gold", 5), ("bread", 4)) }],
            read.Transaction.Changes);
    }

    [Theory]
    [InlineData("{item_amount(\"oven\", \"gold\")}")]
    [InlineData("{item_amount(\"baker\", \"cake\")}")]
    [InlineData("{item_name(\"cake\")}")]
    [InlineData("~ give_item(\"baker\", \"cake\", 1)")]
    [InlineData("~ give_item(\"baker\", \"gold\", -1)")]
    [InlineData("~ move_item(\"baker\", \"oven\", \"gold\", 1)")]
    public void AnUnknownHolderOrItemOrANegativeAmount_FailsTheRead(string line)
    {
        Assert.Throws<StoryReadException>(() => ReadOnce(line));
    }
}
