#nullable enable

using System;
using Godot;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// One character in the dialogue's cast: the root of <c>scenes/dialog/cast_member.tscn</c>, filling the slot
/// <see cref="DialogCastNode"/> gives it. It hands the character's sprite and its aspect ratio to its children, which
/// decide how the sprite scales and aligns in the slot. It fades itself in when the character joins and out when they
/// leave, and is tinted <see cref="ListenerTint"/> while another speaks.
/// </summary>
/// <remarks>
/// In its scene: <see cref="SpriteChangedEventHandler"/> → <c>TextureRect.set_texture</c> and
/// <see cref="AspectChangedEventHandler"/> → <c>AspectRatioContainer.set_ratio</c>.
/// </remarks>
[GlobalClass]
public partial class DialogCastEntryNode : Control, IDialogCastEntry
{
    /// <summary>The character's full sprite.</summary>
    [Signal] public delegate void SpriteChangedEventHandler(Texture2D sprite);

    /// <summary>The sprite's width divided by its height.</summary>
    [Signal] public delegate void AspectChangedEventHandler(float ratio);

    /// <summary>The modulate of a character who listens while another speaks.</summary>
    [ExportCategory("Tint")]
    [Export] public Color ListenerTint { get; set; } = new(0.65f, 0.65f, 0.65f);

    /// <summary>How long the character takes to change to or from <see cref="ListenerTint"/>, in seconds.</summary>
    [Export] public float TintFade { get; set; } = 0.25f;

    /// <summary>How long the character takes to fade in when they join, in seconds.</summary>
    [ExportCategory("Fades")]
    [Export] public float EnterFade { get; set; } = 0.5f;

    /// <summary>How long the character takes to fade out when they leave, in seconds.</summary>
    [Export] public float ExitFade { get; set; } = 0.5f;

    private Tween? _fade;
    private bool _entered;

    public override void _Ready() => MouseFilter = MouseFilterEnum.Ignore;

    public void ShowCharacter(Texture2D full)
    {
        EmitSignal(SignalName.SpriteChanged, full);
        if (full.GetHeight() > 0)
            EmitSignal(SignalName.AspectChanged, (float)full.GetWidth() / full.GetHeight());
    }

    public void Enter(bool speaking)
    {
        // The first time, from transparent; coming back while leaving, from where the fade-out has got to.
        if (!_entered)
            Modulate = Tint(speaking) with { A = 0f };
        _entered = true;
        Fade(Tint(speaking), EnterFade);
    }

    public void ShowSpeaking(bool speaking) => Fade(Tint(speaking), TintFade);

    public void Leave(Action left) => Fade(Modulate with { A = 0f }, ExitFade, left);

    private Color Tint(bool speaking) => speaking ? Colors.White : ListenerTint;

    /// <summary>
    /// Tweens the modulate to <paramref name="to"/>, in place of any fade it was in, and then runs
    /// <paramref name="done"/>, unless another fade replaced this one first.
    /// </summary>
    private void Fade(Color to, float duration, Action? done = null)
    {
        _fade?.Kill();
        var tween = CreateTween();
        tween.TweenProperty(this, "modulate", to, Mathf.Max(0f, duration));
        tween.TweenCallback(Callable.From(() =>
        {
            if (_fade != tween)
                return;
            _fade = null;
            done?.Invoke();
        }));
        _fade = tween;
    }
}
