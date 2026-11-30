#nullable enable

using Godot;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// A short message that fades in, stays for <see cref="Duration"/> seconds and fades out again. Each
/// <see cref="ShowMessage"/> raises <see cref="MessageChanged"/> for the label inside it, and a new message
/// replaces the one showing. It hides itself when the message is gone.
/// </summary>
public partial class ToastNode : PanelContainer
{
    /// <summary>The message to show; connect to the label's <c>set_text</c>.</summary>
    [Signal] public delegate void MessageChangedEventHandler(string message);

    /// <summary>How long the message stays fully visible, in seconds.</summary>
    [Export] public float Duration { get; set; } = 4f;

    /// <summary>How long it takes to fade in, and to fade out, in seconds.</summary>
    [Export] public float Fade { get; set; } = 0.25f;

    private Tween? _tween;

    public void ShowMessage(string message)
    {
        EmitSignalMessageChanged(message);

        _tween?.Kill();
        Modulate = Modulate with { A = 0f };
        Visible = true;

        _tween = CreateTween();
        _tween.TweenProperty(this, "modulate:a", 1f, Fade);
        _tween.TweenInterval(Duration);
        _tween.TweenProperty(this, "modulate:a", 0f, Fade);
        _tween.TweenCallback(Callable.From(() => Visible = false));
    }
}
