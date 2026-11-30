using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using static InteractiveFiction.Domain.Tests.support.StoryCompiler;
using static InteractiveFiction.Domain.Tests.support.WorldBuilder;

namespace InteractiveFiction.Domain.Tests.locations.models;

public sealed class LocationStoryIntegrationTests
{
    private static StoryRead ReadOnce(string body)
    {
        var runtime = Runtime("EXTERNAL location_name(location)\n" + body);
        new LocationStoryIntegration().Register(runtime);
        return runtime.Read(EmptyWorld().SetAll(Places("tavern")), 0);
    }

    [Fact]
    public void LocationName_IsTheDisplayName()
    {
        Assert.Equal("Tavern", ReadOnce("""{location_name("tavern")}""").Text);
    }

    [Fact]
    public void AnUnknownLocation_FailsTheRead()
    {
        Assert.Throws<StoryReadException>(() => ReadOnce("""{location_name("castle")}"""));
    }
}
