using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using InteractiveFiction.World.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.time.models;

public sealed class ClockStoryIntegrationTests
{
    private const string Externals = """
        EXTERNAL current_slot()
        EXTERNAL current_day()
        EXTERNAL advance_time(slots)

        """;

    private static readonly DayConfiguration ThreeSlots = Day("morning", "afternoon", "evening");

    private static StoryRead ReadOnce(string body, uint now = 0, DayConfiguration? day = null)
    {
        var runtime = Runtime(Externals + body);
        new ClockStoryIntegration(day ?? ThreeSlots).Register(runtime);
        Assert.Empty(runtime.MissingBindings);
        return runtime.Read(EmptyWorld().AdvanceTime((int)now), 0);
    }

    [Theory]
    [InlineData(0u, "morning 0")]
    [InlineData(2u, "evening 0")]
    [InlineData(3u, "morning 1")]
    [InlineData(7u, "afternoon 2")]
    public void CurrentSlotAndDay_AreTheTimeModuloAndDividedByTheDay(uint now, string expected)
    {
        Assert.Equal(expected, ReadOnce("{current_slot()} {current_day()}", now).Text);
    }

    [Fact]
    public void CurrentSlot_WorksAsAnInkCondition()
    {
        var read = ReadOnce("""{current_slot() == "evening": The lamps are lit.|It is light.}""", now: 2);

        Assert.Equal("The lamps are lit.", read.Text);
    }

    [Fact]
    public void AdvanceTime_IsSeenWithinTheSameRead_AndCommittedAsTheAdvance()
    {
        var read = ReadOnce("""
            ~ advance_time(2)
            It is now {current_slot()} of day {current_day()}.
            """, now: 2);

        Assert.Equal("It is now afternoon of day 1.", read.Text);
        Assert.Equal(2, read.Transaction.TimeAdvance);
        Assert.Equal(4u, read.Transaction.World.Now);
        Assert.Empty(read.Transaction.Changes);
        Assert.Equal(["advance_time(2)"], read.Transaction.Calls);
    }

    [Fact]
    public void AdvanceTime_Negative_MovesBackButNotBeforeTheFirstSlot()
    {
        var read = ReadOnce("""
            ~ advance_time(-5)
            {current_slot()} {current_day()}
            """, now: 1);

        Assert.Equal("morning 0", read.Text);
        Assert.Equal(-1, read.Transaction.TimeAdvance);
    }

    [Theory]
    [InlineData("{current_slot()}")]
    [InlineData("{current_day()}")]
    [InlineData("~ advance_time(1)")]
    public void ADayWithoutSlots_FailsTheRead(string line)
    {
        Assert.Throws<StoryReadException>(() => ReadOnce(line, day: DayConfiguration.Empty));
    }

    [Fact]
    public void TheDay_IsTheOneGiven_NotTheWorlds()
    {
        var world = EmptyWorld().SetAll(Day("dawn", "dusk").Slots).AdvanceTime(1);
        var runtime = Runtime(Externals + "{current_slot()}");
        new ClockStoryIntegration(ThreeSlots).Register(runtime);

        Assert.Equal("afternoon", runtime.Read(world, 0).Text);
    }

    [Fact]
    public void Constructor_RequiresADay()
    {
        Assert.Throws<ArgumentNullException>(() => new ClockStoryIntegration(null!));
    }
}
