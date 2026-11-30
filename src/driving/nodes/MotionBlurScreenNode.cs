#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The full-screen rectangle that draws the motion blur: its <see cref="ShaderMaterial"/> runs
/// <c>motion_blur.gdshader</c> over what is already on screen. It hides itself while the blur is 0, so the pass costs
/// nothing while the view is sharp.
/// </summary>
/// <remarks>Lives in <c>scenes/motion_blur.tscn</c>, under a <see cref="MotionBlurNode"/>.</remarks>
[GlobalClass]
public partial class MotionBlurScreenNode : ColorRect
{
    private static readonly StringName StrengthParameter = "strength";
    private static readonly StringName FlowParameter = "flow";
    private static readonly StringName MaskParameter = "mask";

    /// <summary>How long the streak is, as a share of the screen's width. Connect the blur's <c>StrengthChanged</c> here.</summary>
    public void OnStrengthChanged(float strength)
    {
        Visible = strength > 0;
        if (Material is ShaderMaterial material)
            material.SetShaderParameter(StrengthParameter, strength);
    }

    /// <summary>
    /// The direction, on screen, the world moves in; the streak trails behind it. Connect the blur's
    /// <c>FlowChanged</c> here.
    /// </summary>
    public void OnFlowChanged(Vector2 flow)
    {
        if (Material is ShaderMaterial material)
            material.SetShaderParameter(FlowParameter, flow);
    }

    /// <summary>Where the player is, in its alpha; kept sharp. Connect the mask's <c>MaskChanged</c> here.</summary>
    public void OnMaskChanged(Texture2D mask)
    {
        if (Material is ShaderMaterial material)
            material.SetShaderParameter(MaskParameter, mask);
    }
}
