using InteractiveFiction.Locations.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.time.models;

public sealed class TimeWorldExtensionsTests
{
    [Fact]
    public void Day_ListsTheWorldsSlotsInOrder()
    {
        var world = WorldOf(Day("morning", "afternoon", "evening"), Places());

        Assert.Equal(
            [Slot("morning"), Slot("afternoon"), Slot("evening")],
            world.Day().Slots.Select(slot => slot.Id));
        Assert.Equal(2, world.Day().IndexOf(Slot("evening")));
    }

    [Fact]
    public void Validate_ADayWithSlots_HasNoWarnings()
    {
        Assert.Empty(WorldOf(Day("morning"), Places()).ValidateDay());
    }

    [Fact]
    public void Validate_ReportsADayWithoutSlots()
    {
        Assert.Equal([new NoDaySlots()], WorldOf(Day(), Places()).ValidateDay());
    }

    [Fact]
    public void Day_InAWorldWithoutSlots_Throws()
    {
        var world = new GameWorld(typeof(Location));

        Assert.Throws<UnsupportedWorldTypeException>(() => world.Day());
    }
}
