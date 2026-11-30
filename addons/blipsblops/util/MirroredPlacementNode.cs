#nullable enable

using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// A control that can be mirrored left to right across its parent: a panel in the bottom-left corner moves to the
/// bottom-right, keeping its margin, its size and its distance from the bottom. Tell it with
/// <see cref="OnMirroredChanged"/>, such as when a scene that can be played either way round starts.
/// </summary>
/// <remarks>
/// It mirrors the placement it is given in the editor, which it takes as it enters the tree: its horizontal anchors
/// and offsets swap sides, and it grows the other way. Mirrored again or not, it is always placed as authored or as
/// the mirror of that, so it may be told as often as needed, synchronously or deferred. It moves only itself; what it
/// holds keeps its own layout and order, except that on a horizontal <see cref="BoxContainer"/> it lines what it holds
/// up against the other side (<c>alignment</c> Begin and End swap), so a readout packed against the left of a wide box
/// sits against its right. Use it on a control that is not laid out by a container.
/// </remarks>
[GlobalClass]
public partial class MirroredPlacementNode : Control
{
    private float _anchorLeft;
    private float _anchorRight;
    private float _offsetLeft;
    private float _offsetRight;
    private GrowDirection _grow;
    private BoxContainer.AlignmentMode? _alignment;
    private bool _authored;
    private bool _mirrored;

    public override void _Ready()
    {
        _anchorLeft = AnchorLeft;
        _anchorRight = AnchorRight;
        _offsetLeft = OffsetLeft;
        _offsetRight = OffsetRight;
        _grow = GrowHorizontal;
        // The script is a Control in C#, whatever type of node it is on, so the box is asked for by its Godot class.
        _alignment = IsClass(nameof(BoxContainer)) && !Get(BoxContainer.PropertyName.Vertical).AsBool()
            ? (BoxContainer.AlignmentMode)Get(BoxContainer.PropertyName.Alignment).AsInt32()
            : null;
        _authored = true;
        Place();
    }

    /// <summary>Whether to show it mirrored: <c>true</c> for the mirror of its authored placement, <c>false</c> for that.</summary>
    public void OnMirroredChanged(bool mirrored)
    {
        _mirrored = mirrored;
        if (_authored)
            Place();
    }

    private void Place()
    {
        if (_mirrored)
        {
            SetAnchor(Side.Left, 1 - _anchorRight);
            SetAnchor(Side.Right, 1 - _anchorLeft);
            OffsetLeft = -_offsetRight;
            OffsetRight = -_offsetLeft;
            GrowHorizontal = _grow switch
            {
                GrowDirection.Begin => GrowDirection.End,
                GrowDirection.End => GrowDirection.Begin,
                _ => _grow,
            };
            Align(_alignment switch
            {
                BoxContainer.AlignmentMode.Begin => BoxContainer.AlignmentMode.End,
                BoxContainer.AlignmentMode.End => BoxContainer.AlignmentMode.Begin,
                var alignment => alignment,
            });
        }
        else
        {
            SetAnchor(Side.Left, _anchorLeft);
            SetAnchor(Side.Right, _anchorRight);
            OffsetLeft = _offsetLeft;
            OffsetRight = _offsetRight;
            GrowHorizontal = _grow;
            Align(_alignment);
        }
    }

    private void Align(BoxContainer.AlignmentMode? alignment)
    {
        if (alignment is { } mode)
            Set(BoxContainer.PropertyName.Alignment, (int)mode);
    }
}
