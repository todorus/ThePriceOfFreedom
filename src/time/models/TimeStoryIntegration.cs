using InteractiveFiction.Story.Models;

namespace InteractiveFiction.Time.Models;

/// <summary>What stories can read about the time of day. An unknown time slot fails the read.</summary>
/// <remarks><code>EXTERNAL slot_name(slot)</code></remarks>
public sealed class TimeStoryIntegration : IStoryIntegration
{
    public string Name => "time";

    public void Register(StoryRuntime runtime) =>
        runtime.Query<string, string>("slot_name", (world, slot) => world.Get<DaySlot>(slot).Name);
}
