using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.world.models;

public sealed class WorldLedgerTests
{
    private static readonly WorldLedger Start = new(
        new GameWorld(typeof(Location), typeof(Character))
            .Set(Place("tavern"))
            .Set(Place("forge"))
            .Set(Character("smith", "forge")));

    private static Location Renamed(string id, string name) => new(At(id), name);

    [Fact]
    public void NewLedger_IsAtRevisionZero()
    {
        Assert.Equal(0, Start.Revision);
        Assert.Equal("Tavern", Start.World.Get<Location>("tavern").Name);
    }

    [Fact]
    public void Apply_MergesTheChangesAsOneRevision()
    {
        var commit = Start.Apply([Renamed("tavern", "Goat"), Character("smith", "tavern")], basedOn: 0);

        Assert.Equal(1, commit.Ledger.Revision);
        Assert.Equal("Goat", commit.Ledger.World.Get<Location>("tavern").Name);
        Assert.Equal("Forge", commit.Ledger.World.Get<Location>("forge").Name);
        Assert.Equal([At("tavern")], commit.Ledger.World.Get<Character>("smith").Schedule);
        Assert.Empty(commit.Conflicts);
        Assert.Equal(0, Start.Revision);
    }

    [Fact]
    public void Apply_MergesOntoTheLatestWorld_SoChangesToOtherInstancesSurvive()
    {
        var first = Start.Apply([Renamed("tavern", "Goat")], basedOn: 0).Ledger;

        var second = first.Apply([Renamed("forge", "Anvil")], basedOn: 0);

        Assert.Equal(2, second.Ledger.Revision);
        Assert.Equal("Goat", second.Ledger.World.Get<Location>("tavern").Name);
        Assert.Equal("Anvil", second.Ledger.World.Get<Location>("forge").Name);
        Assert.Empty(second.Conflicts);
    }

    [Fact]
    public void Apply_AnInstanceChangedAfterTheBase_IsAConflictButStillWins()
    {
        var first = Start.Apply([Renamed("tavern", "Goat")], basedOn: 0).Ledger;

        var second = first.Apply([Renamed("tavern", "Boar"), Renamed("forge", "Anvil")], basedOn: 0);

        Assert.Equal([new WorldEntityKey(typeof(Location), "tavern")], second.Conflicts);
        Assert.Equal("Boar", second.Ledger.World.Get<Location>("tavern").Name);
        Assert.Equal("Location \"tavern\"", second.Conflicts[0].ToString());
    }

    [Fact]
    public void Apply_BasedOnTheLatestRevision_HasNoConflict()
    {
        var first = Start.Apply([Renamed("tavern", "Goat")], basedOn: 0).Ledger;

        Assert.Empty(first.Apply([Renamed("tavern", "Boar")], basedOn: 1).Conflicts);
    }

    [Fact]
    public void Apply_TheSameInstanceTwiceInOneChange_KeepsTheLastAndIsNoConflict()
    {
        var commit = Start.Apply([Renamed("tavern", "Goat"), Renamed("tavern", "Boar")], basedOn: 0);

        Assert.Equal("Boar", commit.Ledger.World.Get<Location>("tavern").Name);
        Assert.Empty(commit.Conflicts);
    }

    [Fact]
    public void Apply_ATimeAdvance_MovesTimeAsANewRevision()
    {
        var commit = Start.Apply([], basedOn: 0, timeAdvance: 2);

        Assert.Equal(1, commit.Ledger.Revision);
        Assert.Equal(2u, commit.Ledger.World.Now);
        Assert.Empty(commit.Conflicts);
    }

    [Fact]
    public void Apply_TimeAdvancesFromSeveralSources_AddUpWithoutConflict()
    {
        var first = Start.Apply([Renamed("tavern", "Goat")], basedOn: 0, timeAdvance: 1).Ledger;

        var second = first.Apply([], basedOn: 0, timeAdvance: 2);

        Assert.Equal(3u, second.Ledger.World.Now);
        Assert.Equal("Goat", second.Ledger.World.Get<Location>("tavern").Name);
        Assert.Empty(second.Conflicts);
    }

    [Fact]
    public void Apply_NoChanges_LeavesTheLedgerAsItIs()
    {
        var commit = Start.Apply([], basedOn: 0);

        Assert.Same(Start, commit.Ledger);
        Assert.Empty(commit.Conflicts);
    }

    [Fact]
    public void Apply_AnInvalidRequest_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Start.Apply([Place("cellar")], basedOn: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Start.Apply([Place("cellar")], basedOn: -1));
        Assert.Throws<ArgumentNullException>(() => Start.Apply([null!], basedOn: 0));
        Assert.Throws<UnsupportedWorldTypeException>(
            () => Start.Apply([new InteractiveFiction.Items.Models.ItemType(Item("coin"), "Coin")], basedOn: 0));
        Assert.Throws<ArgumentNullException>(() => new WorldLedger(null!));
    }

    [Fact]
    public void Apply_AddsAnInstanceWithANewId()
    {
        IIdentifiable cellar = Place("cellar");

        var commit = Start.Apply([cellar], basedOn: 0);

        Assert.True(commit.Ledger.World.Contains<Location>("cellar"));
    }
}
