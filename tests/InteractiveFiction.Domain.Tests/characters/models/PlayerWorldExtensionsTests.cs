using InteractiveFiction.Characters.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.characters.models;

public sealed class PlayerWorldExtensionsTests
{
    /// <summary>The courier starts at the docks; the client has a schedule but no start location.</summary>
    private static readonly GameWorld City = WorldOf(
        Day("morning", "evening"),
        Places("docks", "tower", "bar"),
        Resident("courier", "docks"),
        Character("client", "tower", "bar"));

    [Fact]
    public void PlayerCharacter_IsTheCharacterThePlayerPlays()
    {
        var player = City.WithPlayer("courier").PlayerCharacter();

        Assert.Equal(Who("courier"), player?.Id);
    }

    [Fact]
    public void PlayerCharacter_WithoutAPlayer_IsNull()
    {
        Assert.Null(City.PlayerCharacter());
    }

    [Fact]
    public void PlayerCharacter_ThatIsNotOneOfTheCharacters_Throws()
    {
        Assert.Throws<UnknownWorldIdException>(() => City.WithPlayer("stranger").PlayerCharacter());
    }

    [Fact]
    public void PlayerCharacter_InAWorldThatHoldsNoPlayer_Throws()
    {
        var world = new GameWorld(typeof(Character));

        Assert.Throws<UnsupportedWorldTypeException>(() => world.PlayerCharacter());
    }

    [Fact]
    public void LocationNow_WithoutSchedules_IsWhereTheCharacterStarted_WhateverTheTime()
    {
        Assert.Equal(At("docks"), City.LocationNow(Who("courier")));
        Assert.Equal(At("docks"), City.AdvanceTime(1).LocationNow(Who("courier")));
        Assert.Null(City.LocationNow(Who("client")));
    }

    [Fact]
    public void LocationNow_WithoutSchedules_DoesNotNeedADay()
    {
        var world = EmptyWorld().SetAll(Places("docks")).Set(Resident("courier", "docks"));

        Assert.Equal(At("docks"), world.LocationNow(Who("courier")));
    }

    [Fact]
    public void LocationNow_WithSchedules_FollowsTheScheduleForTheCurrentSlot()
    {
        var world = City.WithSchedules();

        Assert.Equal(At("tower"), world.LocationNow(Who("client")));
        Assert.Equal(At("bar"), world.AdvanceTime(1).LocationNow(Who("client")));
        Assert.Equal(At("tower"), world.AdvanceTime(2).LocationNow(Who("client")));
    }

    [Fact]
    public void LocationNow_WithSchedules_KeepsAStorysMoveForTheRestOfTheSlot()
    {
        var world = City.WithSchedules();
        world = world.Set(world.Get<Character>("client").MoveTo(At("docks"), world.Now));

        Assert.Equal(At("docks"), world.LocationNow(Who("client")));
        Assert.Equal(At("bar"), world.AdvanceTime(1).LocationNow(Who("client")));
    }

    [Fact]
    public void LocationNow_OfAnUnknownCharacter_Throws()
    {
        Assert.Throws<UnknownWorldIdException>(() => City.LocationNow(Who("stranger")));
    }

    [Fact]
    public void ValidatePlayer_APlayerWhoIsOneOfTheCharacters_HasNoWarnings()
    {
        Assert.Empty(City.WithPlayer("courier").ValidatePlayer());
    }

    [Fact]
    public void ValidatePlayer_ReportsAMissingPlayer()
    {
        Assert.Equal([new NoPlayerCharacter()], City.ValidatePlayer());
    }

    [Fact]
    public void ValidatePlayer_ReportsAPlayerCharacterMissingFromTheWorld()
    {
        Assert.Equal([new UnknownPlayerCharacter(Who("stranger"))], City.WithPlayer("stranger").ValidatePlayer());
    }

    [Fact]
    public void PlayerWarnings_DescribeTheProblemForTheDesigner()
    {
        Assert.Equal(
            "The world has no player character, so the game does not know where the player is.",
            new NoPlayerCharacter().Message);
        Assert.Equal(
            "The player character \"stranger\" is not one of the world's characters; add it to the characters.",
            new UnknownPlayerCharacter(Who("stranger")).Message);
    }

    [Fact]
    public void MovePlayer_GivesThePlayerCharacter_MovedThereNow()
    {
        var world = City.WithPlayer("courier").AdvanceTime(1);

        var moved = world.MovePlayer(At("bar"));

        Assert.Equal(Who("courier"), moved?.Id);
        Assert.Equal(At("bar"), moved?.Location);
        Assert.Equal(At("bar"), world.Set(moved!).LocationNow(Who("courier")));
    }

    [Fact]
    public void MovePlayer_WithoutAPlayer_IsNull()
    {
        Assert.Null(City.MovePlayer(At("bar")));
    }

    [Fact]
    public void MovePlayer_ToALocationTheWorldDoesNotHold_Throws()
    {
        Assert.Throws<UnknownWorldIdException>(() => City.WithPlayer("courier").MovePlayer(At("moon")));
    }
}
