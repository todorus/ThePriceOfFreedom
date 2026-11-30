using InteractiveFiction.Time.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Story.Nodes;

namespace InteractiveFiction.Time.Nodes;

/// <summary>Lets stories read time slot names; see <see cref="TimeStoryIntegration"/>.</summary>
public partial class TimeStoryNode : StoryIntegrationNode
{
    protected override IStoryIntegration CreateIntegration() => new TimeStoryIntegration();
}
