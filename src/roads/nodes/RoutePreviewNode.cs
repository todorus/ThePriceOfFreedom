#nullable enable

namespace InteractiveFiction.Roads.Nodes;

/// <summary>
/// Draws the route to the hovered location, as <see cref="MapLinesNode"/> does, but drawn in from the player's
/// location towards the destination over <see cref="MapLinesNode.Reveal"/> (0.3 s unless set), and faded out over
/// <see cref="MapLinesNode.FadeOut"/> (0.5 s unless set) once the hover ends. A route still fading out stays under the
/// next one while it draws in. While it is previewed, it pulses slightly towards white every
/// <see cref="MapLinesNode.PulsePeriod"/> (1.2 s unless set).
/// </summary>
public partial class RoutePreviewNode : MapLinesNode
{
    public RoutePreviewNode()
    {
        Reveal = 0.3f;
        FadeOut = 0.5f;
        PulsePeriod = 1.2f;
    }
}
