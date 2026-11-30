using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.story.models;

/// <summary>Every feature's integration bound to one story, as the story scene does.</summary>
public sealed class StoryIntegrationsTests
{
    private static readonly DayConfiguration Evening = Day("evening");

    private static readonly IStoryIntegration[] All =
    [
        new ItemStoryIntegration(),
        new CharacterStoryIntegration(Evening),
        new LocationStoryIntegration(),
        new TimeStoryIntegration(),
        new ClockStoryIntegration(Evening),
    ];

    private static readonly GameWorld Village = WorldOf(
            Evening,
            Places("tavern"),
            Resident("smith", "tavern") with { Inventory = Stock(("gold", 1)) })
        .WithItemTypes("gold");

    [Fact]
    public void Integrations_HaveDistinctNamesAndFunctions()
    {
        var runtime = Runtime("Hi.");

        foreach (var integration in All)
            integration.Register(runtime);

        Assert.Equal(All.Length, All.Select(integration => integration.Name).Distinct().Count());
    }

    [Fact]
    public void OneRead_SeesAChangeFromOneFeatureInTheFunctionsOfAnother()
    {
        var runtime = Runtime("""
            EXTERNAL give_item(holder, item, amount)
            EXTERNAL item_amount(holder, item)
            EXTERNAL character_name(character)
            EXTERNAL location_of_at_time(character, slot)
            EXTERNAL location_name(location)
            EXTERNAL slot_name(slot)
            ~ give_item(location_of_at_time("smith", "evening"), "gold", 3)
            In the {slot_name("evening")}, {character_name("smith")} leaves {item_amount("tavern", "gold")} gold at {location_name(location_of_at_time("smith", "evening"))}.
            """);
        foreach (var integration in All)
            integration.Register(runtime);

        var read = runtime.Read(Village, revision: 4);

        Assert.Empty(runtime.MissingBindings);
        Assert.Equal("In the Evening, Smith leaves 3 gold at Tavern.", read.Text);
        Assert.Equal(["give_item(\"tavern\", \"gold\", 3)"], read.Transaction.Calls);
        Assert.Equal(4, read.Transaction.BaseRevision);

        var commit = new WorldLedger(Village).Apply([], 0);
        Assert.Equal(0, commit.Ledger.Revision);
    }

    [Fact]
    public void ACommittedRead_IsMergedIntoTheLatestWorld()
    {
        var runtime = Runtime("""
            EXTERNAL give_item(holder, item, amount)
            ~ give_item("smith", "gold", 2)
            Paid.
            """);
        foreach (var integration in All)
            integration.Register(runtime);
        var ledger = new WorldLedger(Village);

        var read = runtime.Read(ledger.World, ledger.Revision);
        var commit = ledger.Apply(read.Transaction.Changes, read.Transaction.BaseRevision);

        Assert.Equal(1, commit.Ledger.Revision);
        Assert.Equal(3, commit.Ledger.World.InventoryOf("smith").AmountOf(Item("gold")));
        Assert.Empty(commit.Conflicts);
    }

    [Fact]
    public void AdvancingTime_IsSeenByTheCharacterFunctionsInTheSameRead()
    {
        var day = Day("morning", "evening");
        var world = WorldOf(day, Places("forge", "tavern"), Character("smith", "forge", "tavern")).WithSchedules();
        var runtime = Runtime("""
            EXTERNAL location_of(character)
            EXTERNAL is_at(character, location)
            EXTERNAL advance_time(slots)
            EXTERNAL current_slot()
            {location_of("smith")}
            ~ advance_time(1)
            {current_slot()}: {location_of("smith")} {is_at("smith", "tavern")}
            """);
        new CharacterStoryIntegration(day).Register(runtime);
        new ClockStoryIntegration(day).Register(runtime);
        var ledger = new WorldLedger(world);

        var first = runtime.Read(ledger.World, ledger.Revision);
        var second = runtime.Read(first.Transaction.World, ledger.Revision);
        var commit = ledger.Apply(second.Transaction.Changes, second.Transaction.BaseRevision, second.Transaction.TimeAdvance);

        Assert.Equal("forge", first.Text);
        Assert.Equal("evening: tavern true", second.Text);
        Assert.Equal(1u, commit.Ledger.World.Now);
    }
}
