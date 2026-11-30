using InteractiveFiction.Locations.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Story.Nodes;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>Lets stories read location names; see <see cref="LocationStoryIntegration"/>.</summary>
public partial class LocationStoryNode : StoryIntegrationNode
{
    protected override IStoryIntegration CreateIntegration() => new LocationStoryIntegration();
}
