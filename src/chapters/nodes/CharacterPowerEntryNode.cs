#nullable enable

using Godot;
using InteractiveFiction.Chapters.Dto;

namespace InteractiveFiction.Chapters.Nodes;

/// <summary>
/// One character's power on the power shift screen: the root of <c>scenes/chapters/character_power.tscn</c>, an image
/// above a bar. It hands the image and the bar's value to its children, and fills the bar from the power at the
/// chapter's start to the power now as <see cref="Progress"/> goes from 0 to 1, which its <c>AnimationPlayer</c>'s
/// <c>fill</c> animation does, so the timing and easing are tuned there.
/// </summary>
/// <remarks>
/// In its scene: <see cref="ImageChangedEventHandler"/> → <c>TextureRect.set_texture</c>,
/// <see cref="ValueChangedEventHandler"/> → <c>ProgressBar.set_value</c> (a bar from 0 to 100), and
/// <see cref="ShownEventHandler"/> → <c>AnimationPlayer.play</c> with the extra argument <c>"fill"</c>.
/// </remarks>
[GlobalClass]
public partial class CharacterPowerEntryNode : VBoxContainer, ICharacterPowerEntry
{
    /// <summary>The image to show the character by; <c>null</c> when they have none.</summary>
    [Signal] public delegate void ImageChangedEventHandler(Texture2D? image);

    /// <summary>The bar's value, from 0 to 100.</summary>
    [Signal] public delegate void ValueChangedEventHandler(double value);

    /// <summary>A power was handed over: play the fill.</summary>
    [Signal] public delegate void ShownEventHandler();

    private float _progress;
    private int _before;
    private int _after;

    /// <summary>
    /// How far the bar has filled from the power at the chapter's start (0) to the power now (1). Animated by the
    /// scene's <c>fill</c> animation.
    /// </summary>
    [Export(PropertyHint.Range, "0,1,0.001")]
    public float Progress
    {
        get => _progress;
        set
        {
            _progress = value;
            EmitSignal(SignalName.ValueChanged, Mathf.Lerp(_before, _after, Mathf.Clamp(value, 0f, 1f)));
        }
    }

    public void ShowPower(CharacterPowerDto power)
    {
        _before = power.Value.Before;
        _after = power.Value.After;
        EmitSignal(SignalName.ImageChanged, power.Image!);
        Progress = 0f;
        EmitSignal(SignalName.Shown);
    }
}
