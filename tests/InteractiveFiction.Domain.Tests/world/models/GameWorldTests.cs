using BlipsAndBlops.EventBus.Model;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Items.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.world.models;

public sealed class GameWorldTests
{
    private static readonly GameWorld Places = new GameWorld(typeof(Location))
        .Set(Place("tavern"))
        .Set(Place("forge"));

    [Fact]
    public void Get_ReturnsTheInstanceWithTheId()
    {
        Assert.Equal("Forge", Places.Get<Location>("forge").Name);
    }

    [Fact]
    public void GetAll_ListsEveryInstanceInTheOrderTheyWereSet()
    {
        Assert.Equal([At("tavern"), At("forge")], Places.GetAll<Location>().Select(location => location.Id));
    }

    [Fact]
    public void Contains_TellsWhetherTheIdIsHeld()
    {
        Assert.True(Places.Contains<Location>("tavern"));
        Assert.False(Places.Contains<Location>("castle"));
    }

    [Fact]
    public void NewWorld_HoldsTheGivenTypesWithoutInstances()
    {
        var world = new GameWorld(typeof(Location), typeof(Character));

        Assert.Equal([typeof(Location), typeof(Character)], world.Types);
        Assert.True(world.Holds<Location>());
        Assert.False(world.Holds<ItemType>());
        Assert.Empty(world.GetAll<Location>());
        Assert.Empty(world.GetAll<Character>());
    }

    [Fact]
    public void Set_AnExistingId_ReplacesItInPlace()
    {
        var world = Places.Set(new Location(At("tavern"), "The Drunken Goat"));

        Assert.Equal("The Drunken Goat", world.Get<Location>("tavern").Name);
        Assert.Equal([At("tavern"), At("forge")], world.GetAll<Location>().Select(location => location.Id));
    }

    [Fact]
    public void Set_LeavesTheOriginalWorldUnchanged()
    {
        var added = Places.Set(Place("castle"));
        var replaced = Places.Set(new Location(At("tavern"), "Renamed"));

        Assert.True(added.Contains<Location>("castle"));
        Assert.Equal("Renamed", replaced.Get<Location>("tavern").Name);
        Assert.False(Places.Contains<Location>("castle"));
        Assert.Equal("Tavern", Places.Get<Location>("tavern").Name);
    }

    [Fact]
    public void Set_KeepsEveryTypeSeparate()
    {
        var world = new GameWorld(typeof(Location), typeof(ItemType))
            .Set(Place("cellar"))
            .Set(new ItemType(Item("cellar"), "Cellar Key"));

        Assert.Equal("Cellar", world.Get<Location>("cellar").Name);
        Assert.Equal("Cellar Key", world.Get<ItemType>("cellar").Name);
    }

    [Fact]
    public void Get_AnUnknownId_Throws()
    {
        var exception = Assert.Throws<UnknownWorldIdException>(() => Places.Get<Location>("castle"));

        Assert.Equal(typeof(Location), exception.Type);
        Assert.Equal("castle", exception.Id);
        Assert.Equal("The game world has no Location with the id \"castle\".", exception.Message);
        Assert.IsAssignableFrom<KeyNotFoundException>(exception);
    }

    [Fact]
    public void ATypeTheWorldDoesNotHold_Throws()
    {
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.Get<Character>("smith"));
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.GetAll<Character>());
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.Contains<Character>("smith"));
        var exception = Assert.Throws<UnsupportedWorldTypeException>(() => Places.Set(Character("smith")));

        Assert.Equal(typeof(Character), exception.Type);
        Assert.Equal("The game world does not hold Character; it holds Location.", exception.Message);
        Assert.IsAssignableFrom<InvalidOperationException>(exception);
    }

    [Fact]
    public void ByType_ReadsTheSameInstancesAsTheGenericMembers()
    {
        Assert.True(Places.Holds(typeof(Location)));
        Assert.False(Places.Holds(typeof(Character)));
        Assert.True(Places.Contains(typeof(Location), "forge"));
        Assert.False(Places.Contains(typeof(Location), "castle"));
        Assert.Same(Places.Get<Location>("forge"), Places.Get(typeof(Location), "forge"));
        Assert.Equal(Places.GetAll<Location>(), Places.GetAll(typeof(Location)).Cast<Location>());
    }

    [Fact]
    public void ByType_AnUnknownIdOrType_Throws()
    {
        var unknown = Assert.Throws<UnknownWorldIdException>(() => Places.Get(typeof(Location), "castle"));
        Assert.Equal(typeof(Location), unknown.Type);
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.Get(typeof(Character), "smith"));
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.Contains(typeof(Character), "smith"));
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.GetAll(typeof(Character)));
    }

    [Fact]
    public void SetUntyped_StoresTheValueUnderItsRuntimeType()
    {
        IIdentifiable renamed = new Location(At("tavern"), "Renamed");

        var world = Places.Set(renamed).Set((IIdentifiable)Place("castle"));

        Assert.Equal("Renamed", world.Get<Location>("tavern").Name);
        Assert.Equal([At("tavern"), At("forge"), At("castle")], world.GetAll<Location>().Select(location => location.Id));
        Assert.Throws<UnsupportedWorldTypeException>(() => Places.Set((IIdentifiable)Character("smith")));
        Assert.Throws<ArgumentNullException>(() => Places.Set((IIdentifiable)null!));
    }

    [Fact]
    public void NewWorld_StartsAtTimeZero()
    {
        Assert.Equal(0u, Places.Now);
    }

    [Fact]
    public void AdvanceTime_MovesTimeAndLeavesTheOriginalWorldUnchanged()
    {
        var later = Places.AdvanceTime(3).AdvanceTime(2);

        Assert.Equal(5u, later.Now);
        Assert.Equal(0u, Places.Now);
        Assert.Equal("Tavern", later.Get<Location>("tavern").Name);
    }

    [Fact]
    public void AdvanceTime_ANegativeValue_MovesBackButStopsAtZero()
    {
        var later = Places.AdvanceTime(5);

        Assert.Equal(2u, later.AdvanceTime(-3).Now);
        Assert.Equal(0u, later.AdvanceTime(-9).Now);
        Assert.Equal(0u, Places.AdvanceTime(int.MinValue).Now);
    }

    [Fact]
    public void AdvanceTime_StopsAtTheLargestTime()
    {
        var late = Places.AdvanceTime(int.MaxValue).AdvanceTime(int.MaxValue).AdvanceTime(int.MaxValue);

        Assert.Equal(uint.MaxValue, late.Now);
    }

    [Fact]
    public void Worlds_AtDifferentTimes_AreNotEqual()
    {
        Assert.NotEqual(Places, Places.AdvanceTime(1));
        Assert.Equal(Places.AdvanceTime(1), Places.AdvanceTime(2).AdvanceTime(-1));
        Assert.Equal(Places.AdvanceTime(1).GetHashCode(), Places.AdvanceTime(2).AdvanceTime(-1).GetHashCode());
    }

    [Fact]
    public void Set_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Places.Set<Location>(null!));
    }

    [Fact]
    public void Constructor_RejectsTypesItCannotHold()
    {
        Assert.Throws<ArgumentException>(() => new GameWorld(typeof(string)));
        Assert.Throws<ArgumentException>(() => new GameWorld(typeof(Location), typeof(Location)));
        Assert.Throws<ArgumentNullException>(() => new GameWorld(typeof(Location), null!));
        Assert.Throws<ArgumentNullException>(() => new GameWorld((IEnumerable<Type>)null!));
    }

    [Fact]
    public void Worlds_WithTheSameTypesAndInstances_AreEqual()
    {
        var same = new GameWorld(typeof(Location)).Set(Place("tavern")).Set(Place("forge"));

        Assert.Equal(Places, same);
        Assert.Equal(Places.GetHashCode(), same.GetHashCode());
        Assert.NotEqual(Places, same.Set(Place("castle")));
        Assert.NotEqual(new GameWorld(typeof(Location)), new GameWorld(typeof(DaySlot)));
    }

    [Fact]
    public void DuplicateId_ReportsEveryIdUsedMoreThanOnce()
    {
        Assert.Equal(
            [new DuplicateId("location", "home"), new DuplicateId("location", "inn")],
            DuplicateId.In("location", ["home", "inn", "home", "forge", "inn", "home"]));
        Assert.Empty(DuplicateId.In("location", ["home", "inn"]));
    }

    [Fact]
    public void DuplicateId_DescribesTheProblemForTheDesigner()
    {
        Assert.Equal(
            "More than one character has the id \"twin\"; only the first is used.",
            new DuplicateId("character", "twin").Message);
    }
}
