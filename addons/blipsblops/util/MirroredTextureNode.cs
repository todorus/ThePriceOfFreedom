#nullable enable

using Godot;

namespace BlipsAndBlops.Util;

/// <summary>
/// A texture that can be mirrored left to right: it shows <see cref="MirroredTexture"/> in place of its own
/// <c>Texture</c>, such as an arrow pointing the other way, or, without one, its own texture flipped. Tell it with
/// <see cref="OnMirroredChanged"/>.
/// </summary>
/// <remarks>
/// The texture it is given in the editor is the one it shows unmirrored, taken as it enters the tree. It may be told as
/// often as needed, synchronously or deferred.
/// </remarks>
[GlobalClass]
public partial class MirroredTextureNode : TextureRect
{
    private Texture2D? _texture;
    private bool _flip;
    private bool _authored;
    private bool _mirrored;

    /// <summary>What it shows mirrored. Leave it empty to show its own texture flipped instead.</summary>
    [Export] public Texture2D? MirroredTexture { get; set; }

    public override void _Ready()
    {
        _texture = Texture;
        _flip = FlipH;
        _authored = true;
        Apply();
    }

    /// <summary>Whether to show it mirrored.</summary>
    public void OnMirroredChanged(bool mirrored)
    {
        _mirrored = mirrored;
        if (_authored)
            Apply();
    }

    private void Apply()
    {
        if (_mirrored && MirroredTexture is { } mirrored)
        {
            Texture = mirrored;
            FlipH = _flip;
        }
        else
        {
            Texture = _texture;
            FlipH = _mirrored ? !_flip : _flip;
        }
    }
}
