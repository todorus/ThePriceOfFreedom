using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Locations.Models;

/// <summary>What stories can read about locations. An unknown location fails the read.</summary>
/// <remarks><code>EXTERNAL location_name(location)</code></remarks>
public sealed class LocationStoryIntegration : IStoryIntegration
{
    public string Name => "locations";

    public void Register(StoryRuntime runtime) =>
        runtime.Query<string, string>("location_name", (world, location) => world.Get<Location>(location).Name);
}
