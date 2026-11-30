using InteractiveFiction.Items.Models;
using InteractiveFiction.Story.Models;
using InteractiveFiction.Story.Nodes;

namespace InteractiveFiction.Items.Nodes;

/// <summary>Lets stories read and change inventories; see <see cref="ItemStoryIntegration"/>.</summary>
public partial class ItemStoryNode : StoryIntegrationNode
{
    protected override IStoryIntegration CreateIntegration() => new ItemStoryIntegration();
}
