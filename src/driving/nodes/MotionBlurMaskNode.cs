#nullable enable

using System;
using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Where the player is on screen, so the motion blur leaves the bike and its light trail sharp. A second camera,
/// framed exactly like the driving camera (<see cref="OnFramed"/>), draws only the render layers in
/// <see cref="Layers"/> (the player's), unshaded, onto a transparent background: the mask's alpha is where the player
/// is, and the trail's fade carries through. It hands its texture to the blur's screen with
/// <see cref="MaskChangedEventHandler"/> once it is ready, and only draws while the view is blurred.
/// </summary>
/// <remarks>
/// Lives in <c>scenes/motion_blur.tscn</c>, under a <see cref="MotionBlurNode"/>. It shares the world it is in, so it
/// sees the bike wherever the bike is drawn; it has no depth against the rest of the scene, so a car in front of the
/// bike is left sharp where the bike is behind it.
/// </remarks>
[GlobalClass]
public partial class MotionBlurMaskNode : SubViewport
{
    private Camera3D? _camera;

    /// <summary>The mask, in its alpha. Connect it to the screen's <c>OnMaskChanged</c>.</summary>
    [Signal] public delegate void MaskChangedEventHandler(Texture2D mask);

    /// <summary>The render layers kept sharp: the player's (layer 3, <c>Player</c>).</summary>
    [Export(PropertyHint.Layers3DRender)]
    public uint Layers { get; set; } = 1 << 2;

    /// <summary>The mask's resolution, as a share of the screen's; lower is cheaper and softer at the edges.</summary>
    [Export(PropertyHint.Range, "0.1,1,0.05")]
    public float Resolution { get; set; } = 0.5f;

    public override void _Ready()
    {
        TransparentBg = true;
        DebugDraw = DebugDrawEnum.Unshaded;
        RenderTargetUpdateMode = UpdateMode.Disabled;
        _camera = new Camera3D
        {
            Name = "Camera",
            CullMask = Layers,
            KeepAspect = Camera3D.KeepAspectEnum.Height,
            // None of the scene's fog or glow: only where the player is matters.
            Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.ClearColor },
            Current = true,
        };
        AddChild(_camera);
        EmitSignal(SignalName.MaskChanged, GetTexture());
    }

    /// <summary>
    /// How the driving camera frames the road, and how big the screen is. Connect the blur's <c>MaskFramed</c> here.
    /// </summary>
    public void OnFramed(Transform3D transform, float fieldOfView, Vector2I screenSize)
    {
        if (_camera is null)
            return;
        _camera.GlobalTransform = transform;
        _camera.Fov = fieldOfView;
        var size = new Vector2I(
            Math.Max(1, Mathf.RoundToInt(screenSize.X * Resolution)),
            Math.Max(1, Mathf.RoundToInt(screenSize.Y * Resolution)));
        if (Size != size)
            Size = size;
    }

    /// <summary>
    /// How long the streak is; the mask only draws while it is above 0. Connect the blur's <c>StrengthChanged</c> here.
    /// </summary>
    public void OnStrengthChanged(float strength) =>
        RenderTargetUpdateMode = strength > 0 ? UpdateMode.Always : UpdateMode.Disabled;
}
