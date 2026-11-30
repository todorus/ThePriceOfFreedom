using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.characters.models;

public sealed class CharacterStoryIntegrationTests
{
    private const string Externals = """
        EXTERNAL character_name(character)
        EXTERNAL location_of(character)
        EXTERNAL location_of_at_time(character, slot)
        EXTERNAL is_at(character, location)
        EXTERNAL is_at_time(character, location, slot)
        EXTERNAL move_character(character, location)
        EXTERNAL advance_time(slots)

        """;

    private static readonly DayConfiguration MorningAndEvening = Day("morning", "evening");

    private static readonly GameWorld Village = WorldOf(
        MorningAndEvening,
        Places("forge", "tavern"),
        Character("smith", "forge", "tavern"),
        Character("ghost", "forge", null)).WithSchedules();

    /// <summary>Without schedules: the smith starts at the forge, the ghost nowhere.</summary>
    private static readonly GameWorld Town = WorldOf(
        MorningAndEvening,
        Places("forge", "tavern"),
        Character("smith", "forge", "tavern") with { Location = At("forge") },
        Resident("ghost", null));

    private static StoryRead ReadOnce(string body, uint now = 0, DayConfiguration? day = null, GameWorld? world = null)
    {
        var runtime = Runtime(Externals + body);
        new CharacterStoryIntegration(day ?? MorningAndEvening).Register(runtime);
        new ClockStoryIntegration(day ?? MorningAndEvening).Register(runtime);
        Assert.Empty(runtime.MissingBindings);
        return runtime.Read((world ?? Village).AdvanceTime((int)now), 0);
    }

    [Fact]
    public void CharacterName_IsTheDisplayName()
    {
        Assert.Equal("Smith", ReadOnce("""{character_name("smith")}""").Text);
    }

    [Theory]
    [InlineData(0u, "[forge] [forge]")]
    [InlineData(1u, "[tavern] []")]
    [InlineData(2u, "[forge] [forge]")]
    [InlineData(5u, "[tavern] []")]
    public void LocationOf_FollowsTheScheduleAtTheCurrentTime_AndIsEmptyWhenNowhere(uint now, string expected)
    {
        Assert.Equal(expected, ReadOnce("""[{location_of("smith")}] [{location_of("ghost")}]""", now).Text);
    }

    [Fact]
    public void LocationOfAtTime_FollowsTheScheduleAtTheGivenSlot_WhateverTheTime()
    {
        var read = ReadOnce("""
            [{location_of_at_time("smith", "morning")}] [{location_of_at_time("smith", "evening")}] [{location_of_at_time("ghost", "evening")}]
            """, now: 1);

        Assert.Equal("[forge] [tavern] []", read.Text);
    }

    [Theory]
    [InlineData(0u, "Working.")]
    [InlineData(1u, "Drinking.")]
    public void IsAt_AsksAboutTheCurrentTime(uint now, string expected)
    {
        Assert.Equal(expected, ReadOnce("""{is_at("smith", "tavern"): Drinking.|Working.}""", now).Text);
    }

    [Fact]
    public void IsAtTime_AsksAboutTheGivenSlot()
    {
        var read = ReadOnce("""
            {is_at_time("smith", "tavern", "evening"): Drinking.|Elsewhere.} {is_at_time("smith", "tavern", "morning"): Drinking.|Working.}
            """);

        Assert.Equal("Drinking. Working.", read.Text);
    }

    [Theory]
    [InlineData("{character_name(\"baker\")}")]
    [InlineData("{location_of(\"baker\")}")]
    [InlineData("{location_of_at_time(\"smith\", \"noon\")}")]
    [InlineData("{is_at(\"smith\", \"castle\")}")]
    [InlineData("{is_at_time(\"smith\", \"castle\", \"morning\")}")]
    [InlineData("{is_at_time(\"smith\", \"forge\", \"noon\")}")]
    public void AnUnknownId_FailsTheRead(string line)
    {
        Assert.Throws<StoryReadException>(() => ReadOnce(line));
    }

    [Theory]
    [InlineData("{location_of(\"smith\")}")]
    [InlineData("{is_at(\"smith\", \"forge\")}")]
    public void AskingAboutNow_InADayWithoutSlots_FailsTheRead(string line)
    {
        Assert.Throws<StoryReadException>(() => ReadOnce(line, day: DayConfiguration.Empty));
    }

    [Fact]
    public void Constructor_RequiresADay()
    {
        Assert.Throws<ArgumentNullException>(() => new CharacterStoryIntegration(null!));
    }

    [Fact]
    public void WithoutSchedules_TheCharacterIsAtTheirStartLocation_WhateverTheTime()
    {
        var read = ReadOnce("""
            [{location_of("smith")}] [{location_of_at_time("smith", "evening")}] [{location_of("ghost")}] {is_at("smith", "forge")}
            """, now: 3, world: Town);

        Assert.Equal("[forge] [forge] [] true", read.Text);
    }

    [Fact]
    public void MoveCharacter_MovesThemWithinTheRead_AndRecordsTheChange()
    {
        var read = ReadOnce("""
            ~ move_character("smith", "tavern")
            ~ move_character("ghost", "forge")
            [{location_of("smith")}] [{location_of("ghost")}] {is_at("smith", "tavern")}
            """, now: 2, world: Town);

        Assert.Equal("[tavern] [forge] true", read.Text);
        Assert.Equal(
            [Town.Get<Character>("smith").MoveTo(At("tavern"), 2), Town.Get<Character>("ghost").MoveTo(At("forge"), 2)],
            read.Transaction.Changes);
        Assert.Equal(
            ["move_character(\"smith\", \"tavern\")", "move_character(\"ghost\", \"forge\")"],
            read.Transaction.Calls);
    }

    [Fact]
    public void MoveCharacter_ToNothing_PutsThemNowhere()
    {
        var read = ReadOnce("""
            ~ move_character("smith", "")
            [{location_of("smith")}] {is_at("smith", "forge")}
            """, world: Town);

        Assert.Equal("[] false", read.Text);
        Assert.Null(read.Transaction.World.Get<Character>("smith").Location);
    }

    [Fact]
    public void WithoutSchedules_AMoveLasts_WhenTimeMovesOn()
    {
        var read = ReadOnce("""
            ~ move_character("smith", "tavern")
            ~ advance_time(3)
            [{location_of("smith")}] [{location_of_at_time("smith", "morning")}]
            """, world: Town);

        Assert.Equal("[tavern] [tavern]", read.Text);
    }

    [Fact]
    public void WithSchedules_AMoveHoldsForTheRestOfTheSlot()
    {
        var read = ReadOnce("""
            ~ move_character("ghost", "tavern")
            [{location_of("ghost")}] [{location_of_at_time("ghost", "morning")}] [{location_of_at_time("ghost", "evening")}]
            """);

        Assert.Equal("[tavern] [tavern] []", read.Text);
    }

    [Theory]
    [InlineData(1, "[]")]
    [InlineData(2, "[forge]")]
    public void WithSchedules_OnceTimeMovesOn_TheCharacterIsBackOnTheirSchedule(int slots, string expected)
    {
        var read = ReadOnce($$"""
            ~ move_character("ghost", "tavern")
            ~ advance_time({{slots}})
            [{location_of("ghost")}]
            """);

        Assert.Equal(expected, read.Text);
    }

    [Fact]
    public void WithSchedules_AMoveAfterTimeMovesOn_HoldsInTheNewSlot()
    {
        var read = ReadOnce("""
            ~ advance_time(1)
            ~ move_character("smith", "forge")
            [{location_of("smith")}] [{location_of_at_time("smith", "morning")}]
            """);

        Assert.Equal("[forge] [forge]", read.Text);
    }

    [Theory]
    [InlineData("~ move_character(\"baker\", \"forge\")")]
    [InlineData("~ move_character(\"smith\", \"castle\")")]
    public void MoveCharacter_WithAnUnknownId_FailsTheRead(string line)
    {
        Assert.Throws<StoryReadException>(() => ReadOnce(line, world: Town));
    }
}
