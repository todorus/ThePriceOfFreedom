using InteractiveFiction.Time.Models;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.time.models;

public sealed class DayConfigurationTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void Count_IsTheNumberOfConfiguredSlots(int slots)
    {
        var day = Day(Enumerable.Range(0, slots).Select(i => $"slot{i}").ToArray());

        Assert.Equal(slots, day.Count);
    }

    [Theory]
    [InlineData("morning", 0)]
    [InlineData("afternoon", 1)]
    [InlineData("evening", 2)]
    public void IndexOf_IsTheSlotsPositionInTheDay(string slot, int expected)
    {
        var day = Day("morning", "afternoon", "evening");

        Assert.Equal(expected, day.IndexOf(Slot(slot)));
    }

    [Fact]
    public void IndexOf_UnknownSlot_IsNull()
    {
        var day = Day("morning", "afternoon", "evening");

        Assert.Null(day.IndexOf(Slot("midnight")));
    }

    [Fact]
    public void Find_ReturnsTheSlotWithItsDisplayName()
    {
        var day = new DayConfiguration([
            new DaySlot(Slot("dawn"), "Early Dawn"),
            new DaySlot(Slot("dusk"), "Late Dusk"),
        ]);

        Assert.Equal("Late Dusk", day.Find(Slot("dusk"))?.Name);
        Assert.Null(day.Find(Slot("noon")));
    }

    [Theory]
    [InlineData(0u, "morning", 0u)]
    [InlineData(1u, "afternoon", 0u)]
    [InlineData(2u, "evening", 0u)]
    [InlineData(3u, "morning", 1u)]
    [InlineData(7u, "afternoon", 2u)]
    [InlineData(uint.MaxValue, "morning", 1431655765u)]
    public void ATime_IsASlotOfADay_CountingSlotsModuloTheDay(uint time, string slot, uint day)
    {
        var configuration = Day("morning", "afternoon", "evening");

        Assert.Equal(Slot(slot), configuration.SlotAt(time).Id);
        Assert.Equal(configuration.IndexOf(Slot(slot)), configuration.IndexAt(time));
        Assert.Equal(day, configuration.DayAt(time));
    }

    [Fact]
    public void ATime_InADayWithoutSlots_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => DayConfiguration.Empty.SlotAt(0));
        Assert.Throws<InvalidOperationException>(() => DayConfiguration.Empty.IndexAt(0));
        Assert.Throws<InvalidOperationException>(() => DayConfiguration.Empty.DayAt(0));
    }
}
