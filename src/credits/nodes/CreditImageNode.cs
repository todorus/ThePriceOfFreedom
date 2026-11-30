#nullable enable

using Godot;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>
/// The image half of a credit's page: it draws its texture kept in proportion and centred, and crossfades to the next
/// one, or to blank, over <see cref="FadeSeconds"/> (<see cref="ShowTexture"/>). It draws both textures itself, so it
/// needs no children.
/// </summary>
/// <remarks>
/// The fade follows the frame's process, so it pauses with the game like the rest of the credits. A texture shown
/// again while it fades in changes nothing. In the credit entry: <c>ImageChanged</c> → <see cref="ShowTexture"/> and
/// <c>ImageCleared</c> → <see cref="Clear"/>.
/// </remarks>
[GlobalClass]
public partial class CreditImageNode : Control
{
    /// <summary>How long an image takes to fade in, crossfading from the one before, in seconds; 0 shows it at once.</summary>
    [ExportCategory("Fade")]
    [Export(PropertyHint.Range, "0,3,0.05,or_greater")]
    public float FadeSeconds { get; set; } = 0.3f;

    private Texture2D? _previous;
    private Texture2D? _current;
    private float _faded = 1f;

    /// <summary>The texture showing, or fading in; <c>null</c> for blank.</summary>
    public Texture2D? Current => _current;

    /// <summary>How far the current texture has faded in, from 0 to 1.</summary>
    public float Faded => _faded;

    /// <summary>Fades <paramref name="texture"/> in, crossfading from what shows; <c>null</c> fades to blank.</summary>
    public void ShowTexture(Texture2D? texture)
    {
        if (ReferenceEquals(texture, _current))
            return;
        _previous = _current;
        _current = texture;
        _faded = FadeSeconds > 0f ? 0f : 1f;
        SetProcess(_faded < 1f);
        QueueRedraw();
    }

    /// <summary>Shows nothing, at once.</summary>
    public void Clear()
    {
        _previous = null;
        _current = null;
        _faded = 1f;
        SetProcess(false);
        QueueRedraw();
    }

    public override void _Ready() => SetProcess(_faded < 1f);

    public override void _Process(double delta)
    {
        _faded = FadeSeconds > 0f ? Mathf.Min(1f, _faded + (float)delta / FadeSeconds) : 1f;
        if (_faded >= 1f)
        {
            _previous = null;
            SetProcess(false);
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_previous is not null && _faded < 1f)
            DrawFitted(_previous, 1f - _faded);
        if (_current is not null)
            DrawFitted(_current, _faded);
    }

    private void DrawFitted(Texture2D texture, float alpha)
    {
        var size = texture.GetSize();
        if (size.X <= 0f || size.Y <= 0f || Size.X <= 0f || Size.Y <= 0f)
            return;
        var scale = Mathf.Min(Size.X / size.X, Size.Y / size.Y);
        var fitted = size * scale;
        DrawTextureRect(texture, new Rect2((Size - fitted) / 2f, fitted), false, new Color(1f, 1f, 1f, alpha));
    }
}
