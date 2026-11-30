using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// A control that stands on a point of the screen, such as the one a <see cref="ScreenAnchorNode"/> projects: its
/// <see cref="Pivot"/> (by default the middle of its bottom edge) is kept on the point as it moves or the control
/// resizes. Its children are drawn with it.
/// </summary>
[GlobalClass]
public partial class ScreenFollowerNode : Control
{
    /// <summary>The point of the control that stands on the screen point, as a fraction of its size.</summary>
    [Export] public Vector2 Pivot { get; set; } = new(0.5f, 1f);

    private Vector2 _point;

    public override void _Ready()
    {
        Resized += Place;
        Place();
    }

    /// <summary>The point to stand on, in the viewport's coordinates. Connect the anchor's position signal here.</summary>
    public void OnScreenPositionChanged(Vector2 point)
    {
        _point = point;
        Place();
    }

    /// <summary>
    /// Makes the control and its children see-through, from 0 (opaque) to 1 (gone). Connect a transparency signal here.
    /// </summary>
    public void ShowTransparency(float transparency) =>
        Modulate = Modulate with { A = 1f - Mathf.Clamp(transparency, 0f, 1f) };

    private void Place() => Position = (_point - Size * Pivot).Round();
}
