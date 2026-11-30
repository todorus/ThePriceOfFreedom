using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Story.Nodes;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>Lets stories bring characters on stage, have them leave it, and clear it; see <see cref="StageStoryIntegration"/>.</summary>
public partial class StageStoryNode : StoryIntegrationNode
{
    protected override IStoryIntegration CreateIntegration() => new StageStoryIntegration();
}
