using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.characters.models;

public sealed class CharacterTests
{
    [Fact]
    public void Order_IsZero_UnlessGivenOne()
    {
        Assert.Equal(0, Character("baker").Order);
    }

    [Theory]
    [InlineData(0, "home")]
    [InlineData(1, "market")]
    [InlineData(2, "tavern")]
    public void ScheduledAt_IsTheScheduleEntryForThatSlot(int slot, string expected)
    {
        var character = Character("baker", "home", "market", "tavern");

        Assert.Equal(At(expected), character.ScheduledAt(slot));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(10)]
    public void ScheduledAt_PastTheEndOfTheSchedule_FallsBackToTheLastEntry(int slot)
    {
        var character = Character("baker", "home", "market");

        Assert.Equal(At("market"), character.ScheduledAt(slot));
    }

    [Fact]
    public void ScheduledAt_EmptySchedule_IsNowhere()
    {
        var character = Character("ghost");

        Assert.Null(character.ScheduledAt(0));
    }

    [Fact]
    public void ScheduledAt_UnassignedEntry_IsNowhereDuringThatSlotOnly()
    {
        var character = Character("baker", "home", null, "tavern");

        Assert.Null(character.ScheduledAt(1));
        Assert.Equal(At("tavern"), character.ScheduledAt(2));
    }

    [Fact]
    public void ScheduledAt_NegativeSlot_Throws()
    {
        var character = Character("baker", "home");

        Assert.Throws<ArgumentOutOfRangeException>(() => character.ScheduledAt(-1));
    }

    [Fact]
    public void MoveTo_SetsTheLocationAndWhenItWasMade()
    {
        var moved = Resident("baker", "home").MoveTo(At("market"), now: 7);

        Assert.Equal(At("market"), moved.Location);
        Assert.Equal(7u, moved.MovedAt);
        Assert.Null(moved.MoveTo(null, now: 8).Location);
    }

    [Fact]
    public void WithoutSchedules_TheCharacterIsAtTheirLocation_WhateverTheSlot()
    {
        var character = Character("baker", "home", "market") with { Location = At("tavern") };

        Assert.Equal(At("tavern"), character.LocationDuring(1, followSchedules: false));
        Assert.Equal(At("tavern"), character.LocationNow(now: 3, slotIndex: 1, followSchedules: false));
        Assert.Equal(At("forge"), character.MoveTo(At("forge"), now: 0).LocationNow(9, 1, followSchedules: false));
    }

    [Fact]
    public void WithSchedules_TheCharacterFollowsTheirSchedule_UntilMoved()
    {
        var character = Character("baker", "home", "market") with { Location = At("tavern") };

        Assert.Equal(At("market"), character.LocationDuring(1, followSchedules: true));
        Assert.Equal(At("market"), character.LocationNow(now: 3, slotIndex: 1, followSchedules: true));
    }

    [Fact]
    public void WithSchedules_AMoveHoldsOnlyAtTheTimeItWasMade()
    {
        var moved = Character("baker", "home", "market").MoveTo(At("tavern"), now: 3);

        Assert.Equal(At("tavern"), moved.LocationNow(now: 3, slotIndex: 1, followSchedules: true));
        Assert.Equal(At("home"), moved.LocationNow(now: 4, slotIndex: 0, followSchedules: true));
        Assert.Equal(At("market"), moved.LocationDuring(1, followSchedules: true));
    }
}
