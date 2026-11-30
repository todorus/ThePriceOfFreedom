#nullable enable

using Godot;

namespace InteractiveFiction.Credits.Authoring;

/// <summary>
/// One moment of a person's credit page: an image on the other half of the page and a sound, such as a line their
/// character speaks. Either may be left empty. A credit's pairs play in turn once its page is in place: the image fades
/// in, crossfading from the one before, and the pair shows for the longer of its sound and <see cref="MinimumSeconds"/>,
/// then pauses for <see cref="Delay"/> before the next.
/// </summary>
[Tool]
[GlobalClass]
public partial class CreditPairResource : Resource
{
    private Texture2D? _image;
    private AudioStream? _sound;
    private float _minimumSeconds = 4f;
    private float _delay = 1f;

    /// <summary>The image on the other half of the page, kept in proportion. Left empty, that half fades to blank.</summary>
    [ExportCategory("Pair")]
    [Export]
    public Texture2D? Image
    {
        get => _image;
        set
        {
            if (ReferenceEquals(_image, value))
                return;
            _image = value;
            EmitChanged();
        }
    }

    /// <summary>What plays as the pair starts, on the <c>Voice</c> bus. Left empty, the pair is silent.</summary>
    [Export]
    public AudioStream? Sound
    {
        get => _sound;
        set
        {
            if (ReferenceEquals(_sound, value))
                return;
            _sound = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// The least time the pair shows, in seconds. With a sound it shows for the longer of the sound and this, so a value
    /// shorter than the sound never cuts the sound off.
    /// </summary>
    [Export(PropertyHint.Range, "0,20,0.1,or_greater")]
    public float MinimumSeconds
    {
        get => _minimumSeconds;
        set
        {
            if (_minimumSeconds == value)
                return;
            _minimumSeconds = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// The pause after the pair, in seconds: before the next pair starts, or, after the last pair, before the next
    /// credit moves in.
    /// </summary>
    [Export(PropertyHint.Range, "0,10,0.1,or_greater")]
    public float Delay
    {
        get => _delay;
        set
        {
            if (_delay == value)
                return;
            _delay = value;
            EmitChanged();
        }
    }
}
