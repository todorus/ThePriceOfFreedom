using InteractiveFiction.Story.Models;
using InteractiveFiction.Time.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.time.models;

public sealed class TimeStoryIntegrationTests
{
    private static StoryRead ReadOnce(string body)
    {
        var runtime = Runtime("EXTERNAL slot_name(slot)\n" + body);
        new TimeStoryIntegration().Register(runtime);
        return runtime.Read(EmptyWorld().SetAll(Day("morning").Slots), 0);
    }

    [Fact]
    public void SlotName_IsTheDisplayName()
    {
        Assert.Equal("Morning", ReadOnce("""{slot_name("morning")}""").Text);
    }

    [Fact]
    public void AnUnknownSlot_FailsTheRead()
    {
        Assert.Throws<StoryReadException>(() => ReadOnce("""{slot_name("noon")}"""));
    }
}
