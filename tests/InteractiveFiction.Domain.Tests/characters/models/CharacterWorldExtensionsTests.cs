using InteractiveFiction.Characters.Models;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.characters.models;

public sealed class CharacterWorldExtensionsTests
{
    /// <summary>
    /// Three slots. The innkeeper stays in the tavern all day; the smith comes for a drink in the evening; the
    /// mayor spends both the morning and the afternoon at the town hall.
    /// </summary>
    private static readonly GameWorld Village = WorldOf(
        Day("morning", "afternoon", "evening"),
        Places("tavern", "forge", "townhall", "home"),
        Character("innkeeper", "tavern", "tavern", "tavern"),
        Character("smith", "forge", "forge", "tavern"),
        Character("mayor", "townhall", "townhall", "home")).WithSchedules();

    [Theory]
    [InlineData("smith", "morning", "forge")]
    [InlineData("smith", "afternoon", "forge")]
    [InlineData("smith", "evening", "tavern")]
    [InlineData("mayor", "morning", "townhall")]
    [InlineData("mayor", "afternoon", "townhall")]
    [InlineData("mayor", "evening", "home")]
    public void LocationOf_FollowsTheSchedule(string character, string slot, string expected)
    {
        Assert.Equal(At(expected), Village.LocationOf(Who(character), Slot(slot)));
    }

    [Fact]
    public void CharactersAt_SeveralCharactersAtOneLocation_ReturnsThemAllInConfigurationOrder()
    {
        var present = Village.CharactersAt(At("tavern"), Slot("evening"));

        Assert.Equal([Who("innkeeper"), Who("smith")], present.Select(character => character.Id));
    }

    [Theory]
    [InlineData("morning")]
    [InlineData("afternoon")]
    [InlineData("evening")]
    public void CharactersAt_ACharacterStayingForSeveralSlots_IsThereInEachOfThem(string slot)
    {
        var present = Village.CharactersAt(At("tavern"), Slot(slot));

        Assert.Contains(present, character => character.Id == Who("innkeeper"));
    }

    [Fact]
    public void CharactersAt_TheMayorLeavesTheTownHallInTheEvening()
    {
        Assert.Equal([Who("mayor")], Village.CharactersAt(At("townhall"), Slot("afternoon")).Select(c => c.Id));
        Assert.Empty(Village.CharactersAt(At("townhall"), Slot("evening")));
    }

    [Fact]
    public void CharactersAt_EmptyLocation_IsEmpty()
    {
        Assert.Empty(Village.CharactersAt(At("home"), Slot("morning")));
    }

    /// <summary>
    /// Five slots. The fisher's schedule is two entries short, so the last one (the docks) fills the rest; the
    /// guard's schedule has an extra sixth entry that is never reached.
    /// </summary>
    private static readonly GameWorld Harbour = WorldOf(
        Day("dawn", "morning", "noon", "evening", "night"),
        Places("home", "boat", "docks", "gate", "barracks"),
        Character("fisher", "home", "boat", "docks"),
        Character("guard", "gate", "gate", "gate", "barracks", "barracks", "gate")).WithSchedules();

    [Theory]
    [InlineData("dawn", "home")]
    [InlineData("morning", "boat")]
    [InlineData("noon", "docks")]
    [InlineData("evening", "docks")]
    [InlineData("night", "docks")]
    public void LocationOf_ShortSchedule_FallsBackToItsLastEntry(string slot, string expected)
    {
        Assert.Equal(At(expected), Harbour.LocationOf(Who("fisher"), Slot(slot)));
    }

    [Fact]
    public void LocationOf_LongSchedule_IgnoresEntriesPastTheDay()
    {
        Assert.Equal(At("barracks"), Harbour.LocationOf(Who("guard"), Slot("night")));
    }

    [Fact]
    public void CharactersAt_FallbackSlotsCountAsPresence()
    {
        Assert.Equal([Who("fisher")], Harbour.CharactersAt(At("docks"), Slot("night")).Select(c => c.Id));
    }

    [Fact]
    public void SingleSlotDay_EveryoneIsAtTheirOnlyEntry()
    {
        var world = WorldOf(
            Day("always"),
            Places("garden"),
            Character("gardener", "garden"),
            Character("cat", "garden")).WithSchedules();

        Assert.Equal(
            [Who("gardener"), Who("cat")],
            world.CharactersAt(At("garden"), Slot("always")).Select(c => c.Id));
        Assert.Empty(world.ValidateCharacters());
    }

    [Fact]
    public void LocationOf_AnUnknownCharacterOrSlot_Throws()
    {
        var character = Assert.Throws<UnknownWorldIdException>(() => Village.LocationOf(Who("stranger"), Slot("morning")));
        var slot = Assert.Throws<UnknownWorldIdException>(() => Village.LocationOf(Who("smith"), Slot("midnight")));

        Assert.Equal((typeof(Character), "stranger"), (character.Type, character.Id));
        Assert.Equal((typeof(DaySlot), "midnight"), (slot.Type, slot.Id));
    }

    [Fact]
    public void CharactersAt_AnUnknownLocationOrSlot_Throws()
    {
        var slot = Assert.Throws<UnknownWorldIdException>(() => Village.CharactersAt(At("tavern"), Slot("midnight")));
        var location = Assert.Throws<UnknownWorldIdException>(() => Village.CharactersAt(At("castle"), Slot("morning")));

        Assert.Equal((typeof(DaySlot), "midnight"), (slot.Type, slot.Id));
        Assert.Equal((typeof(Location), "castle"), (location.Type, location.Id));
    }

    [Fact]
    public void AWorldWithoutCharacters_CannotAnswer()
    {
        var world = new GameWorld(typeof(DaySlot), typeof(Location)).Set(Place("tavern"));

        Assert.Throws<UnsupportedWorldTypeException>(() => world.ValidateCharacters());
    }

    [Fact]
    public void Get_ReturnsDisplayNamesForWriterIds()
    {
        Assert.Equal("Tavern", Village.Get<Location>("tavern").Name);
        Assert.Equal("Smith", Village.Get<Character>("smith").Name);
        Assert.Equal("Evening", Village.Get<DaySlot>("evening").Name);
    }

    [Fact]
    public void Validate_CleanWorld_HasNoWarnings()
    {
        Assert.Empty(Village.ValidateCharacters());
    }

    [Fact]
    public void Validate_ReportsShortAndLongSchedules()
    {
        Assert.Equal(
            [new ScheduleTooShort(Who("fisher"), 3, 5), new ScheduleTooLong(Who("guard"), 6, 5)],
            Harbour.ValidateCharacters());
    }

    [Fact]
    public void Validate_ReportsAnEmptySchedule()
    {
        var world = WorldOf(Day("morning"), Places("home"), Character("ghost")).WithSchedules();

        Assert.Equal([new EmptySchedule(Who("ghost"))], world.ValidateCharacters());
    }

    [Fact]
    public void Validate_ReportsLocationsMissingFromTheWorld()
    {
        var world = WorldOf(Day("morning", "evening"), Places("home"), Character("traveller", "home", "castle")).WithSchedules();

        Assert.Equal([new UnknownLocation(Who("traveller"), 1, At("castle"))], world.ValidateCharacters());
    }

    [Fact]
    public void Validate_ReportsUnassignedScheduleEntries()
    {
        var world = WorldOf(Day("morning", "noon", "evening"), Places("home"), Character("napper", "home", null, "home")).WithSchedules();

        Assert.Equal([new UnassignedScheduleEntry(Who("napper"), 1)], world.ValidateCharacters());
        Assert.Empty(world.CharactersAt(At("home"), Slot("noon")));
        Assert.Null(world.LocationOf(Who("napper"), Slot("noon")));
    }

    [Fact]
    public void Validate_ADayWithoutSlots_MakesEveryScheduleTooLong()
    {
        var world = WorldOf(Day(), Places("home"), Character("hermit", "home")).WithSchedules();

        Assert.Equal([new ScheduleTooLong(Who("hermit"), 1, 0)], world.ValidateCharacters());
    }

    [Fact]
    public void Warnings_DescribeTheProblemForTheDesigner()
    {
        Assert.Equal(
            "Character \"fisher\" has 3 schedule entries for 5 time slots; the last entry is used for the remaining slots.",
            new ScheduleTooShort(Who("fisher"), 3, 5).Message);
    }

    /// <summary>Without schedules: everyone is where they started, whatever their schedule says.</summary>
    private static readonly GameWorld Town = WorldOf(
        Day("morning", "evening"),
        Places("tavern", "forge"),
        Character("smith", "forge", "tavern") with { Location = At("tavern") },
        Resident("innkeeper", "tavern"),
        Resident("ghost", null));

    [Theory]
    [InlineData("morning")]
    [InlineData("evening")]
    public void WithoutSchedules_EveryoneIsAtTheirLocation_InEverySlot(string slot)
    {
        Assert.Equal(At("tavern"), Town.LocationOf(Who("smith"), Slot(slot)));
        Assert.Null(Town.LocationOf(Who("ghost"), Slot(slot)));
        Assert.Equal([Who("smith"), Who("innkeeper")], Town.CharactersAt(At("tavern"), Slot(slot)).Select(c => c.Id));
        Assert.Empty(Town.CharactersAt(At("forge"), Slot(slot)));
    }

    [Fact]
    public void WithoutSchedules_ReportsCharactersWithoutAStartLocation_AndIgnoresSchedules()
    {
        Assert.Equal([new NoStartLocation(Who("ghost"))], Town.ValidateCharacters());
    }

    [Fact]
    public void WithSchedules_AMissingStartLocationIsFine()
    {
        Assert.Empty(WorldOf(Day("morning"), Places("home"), Character("hermit", "home")).WithSchedules().ValidateCharacters());
    }

    [Fact]
    public void Validate_ReportsAStartLocationMissingFromTheWorld_InEitherMode()
    {
        var world = WorldOf(Day("morning"), Places("home"), Character("traveller", "home") with { Location = At("castle") });

        Assert.Equal([new UnknownStartLocation(Who("traveller"), At("castle"))], world.ValidateCharacters());
        Assert.Equal([new UnknownStartLocation(Who("traveller"), At("castle"))], world.WithSchedules().ValidateCharacters());
    }

    [Fact]
    public void StartLocationWarnings_DescribeTheProblemForTheDesigner()
    {
        Assert.Equal(
            "Character \"ghost\" has no start location and is nowhere until a story moves them.",
            new NoStartLocation(Who("ghost")).Message);
        Assert.Equal(
            "Character \"traveller\" starts at \"castle\", which is not one of the world's locations.",
            new UnknownStartLocation(Who("traveller"), At("castle")).Message);
    }
}
