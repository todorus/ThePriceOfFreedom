#nullable enable

using Godot;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Story.Nodes;
using InteractiveFiction.Time.Authoring;
using InteractiveFiction.Time.Models;

namespace InteractiveFiction.Time.Nodes;

/// <summary>Lets stories read and advance the time of day; see <see cref="ClockStoryIntegration"/>.</summary>
public partial class ClockStoryNode : StoryIntegrationNode
{
    /// <summary>The day to read the world's time with: the same one the game's <c>GameWorldResource</c> holds.</summary>
    [Export] public DayConfigurationResource? Day { get; set; }

    protected override IStoryIntegration CreateIntegration()
    {
        if (Day is null)
            GD.PushWarning($"{nameof(ClockStoryNode)} '{Name}' has no {nameof(Day)}; stories cannot read the time.");

        return new ClockStoryIntegration(Day?.ToDayConfiguration() ?? DayConfiguration.Empty);
    }
}
