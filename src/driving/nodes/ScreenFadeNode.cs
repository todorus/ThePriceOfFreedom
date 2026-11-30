#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// A full-screen rectangle that fades the screen to its colour: <see cref="OnFadeChanged"/> sets how far, from 0 (not
/// at all, and hidden) to 1 (covered).
/// </summary>
[GlobalClass]
public partial class ScreenFadeNode : ColorRect
{
    public override void _Ready() => OnFadeChanged(0);

    /// <summary>How far the screen has faded. Connect the arrival's <c>FadeChanged</c> here.</summary>
    public void OnFadeChanged(float fade)
    {
        var alpha = Mathf.Clamp(fade, 0, 1);
        Color = Color with { A = alpha };
        Visible = alpha > 0;
    }
}
