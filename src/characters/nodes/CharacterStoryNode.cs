#nullable enable

using Godot;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Story.Nodes;
using InteractiveFiction.Time.Authoring;
using InteractiveFiction.Time.Models;

namespace InteractiveFiction.Characters.Nodes;

/// <summary>Lets stories read who is where and move characters; see <see cref="CharacterStoryIntegration"/>.</summary>
public partial class CharacterStoryNode : StoryIntegrationNode
{
    /// <summary>The day to read the world's time with: the same one the game's <c>GameWorldResource</c> holds.</summary>
    [Export] public DayConfigurationResource? Day { get; set; }

    protected override IStoryIntegration CreateIntegration()
    {
        if (Day is null)
            GD.PushWarning($"{nameof(CharacterStoryNode)} '{Name}' has no {nameof(Day)}; stories cannot ask where characters are.");

        return new CharacterStoryIntegration(Day?.ToDayConfiguration() ?? DayConfiguration.Empty);
    }
}
