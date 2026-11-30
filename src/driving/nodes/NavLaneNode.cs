#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// One lane on the nav display: <see cref="CorrectTexture"/> for a lane of the correct fork, <see cref="WrongTexture"/>
/// for one of the fork that leads onto a detour, flipped left to right on a drive to screen left. Its size, stretch and
/// mouse filter are set in its scene.
/// </summary>
/// <remarks><c>scenes/nav_lane.tscn</c> is this node, set up; <see cref="NavIconsNode"/> instantiates it per lane.</remarks>
[GlobalClass]
public partial class NavLaneNode : TextureRect, INavLaneEntry
{
    /// <summary>A lane of the correct fork at the next split.</summary>
    [Export] public Texture2D? CorrectTexture { get; set; }

    /// <summary>A lane of the fork that leads onto a detour.</summary>
    [Export] public Texture2D? WrongTexture { get; set; }

    /// <summary>Whether it shows a lane of the correct fork.</summary>
    public bool Correct { get; private set; }

    /// <summary>Whether it shows mirrored, pointing to screen left.</summary>
    public bool Mirrored { get; private set; }

    public void ShowLane(bool correct, bool mirrored)
    {
        Correct = correct;
        Mirrored = mirrored;
        Texture = correct ? CorrectTexture : WrongTexture;
        FlipH = mirrored;
    }
}
