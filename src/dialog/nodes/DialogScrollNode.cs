#nullable enable

using Godot;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// A scroll view that follows its content down: whenever it grows, the view glides to the bottom, so it always ends
/// on the newest text, or on the choices once they are shown.
/// </summary>
/// <remarks>
/// The content is laid out after it is added, at a moment that depends on the frame (see
/// <c>docs/reveal-cut-off.md</c>), and can grow and shrink again while it settles. So the bottom is not read once when
/// told the content grew: every frame of the glide moves towards where the bottom is then, covering what is left of
/// the distance in what is left of the time.
/// </remarks>
public partial class DialogScrollNode : ScrollContainer
{
    /// <summary>The shortest glide, in seconds, so a small growth still scrolls smoothly.</summary>
    [Export] public float MinimumGlide { get; set; } = 0.35f;

    // How much longer, in seconds, the view glides after the bottom: the time what is new still takes to appear.
    private float _following;

    // Where the glide has the view, to the fraction of a pixel; the view itself only scrolls by whole pixels.
    private float _position;

    /// <summary>
    /// The content grew, and what is new takes <paramref name="duration"/> seconds to appear. Glides to the bottom in
    /// the same time, so the view keeps pace with it. Connect the column's <c>ContentGrew</c> here.
    /// </summary>
    public void OnContentGrew(float duration)
    {
        if (_following <= 0f)
            _position = ScrollVertical;
        _following = Mathf.Max(MinimumGlide, duration);
    }

    public override void _Process(double delta)
    {
        if (_following <= 0f)
            return;

        // Scrolled by the player, or held back because the content shrank: carry on from there.
        if (Mathf.RoundToInt(_position) != ScrollVertical)
            _position = ScrollVertical;

        var step = (float)delta;
        var bar = GetVScrollBar();
        var bottom = (float)Mathf.Max(0, bar.MaxValue - bar.Page);
        if (bottom > _position)
            _position += (bottom - _position) * Mathf.Min(1f, step / _following);
        ScrollVertical = Mathf.RoundToInt(_position);
        _following = Mathf.Max(0f, _following - step);
    }
}
