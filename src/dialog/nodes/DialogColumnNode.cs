#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using InteractiveFiction.Dialog.Dto;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// The dialog's column of text. Each line it is given is added under the previous one and revealed from top to
/// bottom, one after another, so the column grows slowly. Choices appear under the text as a column of buttons, once
/// every line before them is revealed. <see cref="Clear"/> empties it for a new dialogue.
/// </summary>
/// <remarks>
/// Everything it shows waits in one queue, so the choices that arrive right behind a story's last line wait for that
/// line. It answers each line with <see cref="LineRevealedEventHandler"/> and the line's turn once the line is
/// revealed, and a pressed choice with <see cref="ChoicePickedEventHandler"/>, its turn and its position. The turn
/// is only an id to hand back. A hand-off is answered with <see cref="HandedOffEventHandler"/> once everything before
/// it is revealed. Lines use the theme's <c>DialogLine</c> variation of <c>RichTextLabel</c>: narration in its
/// <c>default_color</c> and <c>normal_font</c>, speech in its <c>speech_color</c> and <c>bold_font</c>. The end is a
/// button, The End, in the <c>DialogEnd</c> variation of <c>Button</c>, which raises
/// <see cref="EndPressedEventHandler"/> once when pressed; a failure uses the <c>DialogFailure</c> variation of
/// <c>Label</c>.
/// <para>
/// Its pace is a <see cref="RevealPace"/>. A paragraph is swept down at the player's reading speed, from the game's
/// text options (<see cref="SetTextSpeed"/>), or at their fast-forward speed while they hold the advance
/// (<see cref="SetFastForward"/>), which also shortens the pauses and the choices' fade. <see cref="Hurry"/> finishes
/// what is being shown at once. <see cref="SkipToMap"/>, a debug skip, shows everything at once and picks the first of
/// every choice until the story hands off to the map or ends. Whatever the pace, every line is still answered with
/// <see cref="LineRevealedEventHandler"/> and every pick with <see cref="ChoicePickedEventHandler"/>, in order.
/// </para>
/// </remarks>
public partial class DialogColumnNode : VBoxContainer
{
    /// <summary>The line of this turn is fully revealed.</summary>
    [Signal] public delegate void LineRevealedEventHandler(int turn);

    /// <summary>The player pressed the choice at this position of this turn's choices.</summary>
    [Signal] public delegate void ChoicePickedEventHandler(int turn, int position);

    /// <summary>Everything shown before the hand-off of this turn is revealed: the map can take over.</summary>
    [Signal] public delegate void HandedOffEventHandler(int turn);

    /// <summary>Something new is being shown, which takes this many seconds to appear.</summary>
    [Signal] public delegate void ContentGrewEventHandler(float duration);

    /// <summary>A debug skip is over: the story handed off to the map, ended or failed, or the column was cleared.</summary>
    [Signal] public delegate void SkipEndedEventHandler();

    /// <summary>The player pressed The End, the button the story ends on. Raised once.</summary>
    [Signal] public delegate void EndPressedEventHandler();

    /// <summary>
    /// The top-to-bottom reveal (<c>reveal.gdshader</c>). Without it, text fades in as a whole. Either way the reveal
    /// follows the paragraph's height as it is laid out, frame by frame, so it is never cut short by a height read
    /// before the column laid the paragraph out (see <c>docs/reveal-cut-off.md</c>).
    /// </summary>
    [Export] public Shader? RevealShader { get; set; }

    /// <summary>The height of the reveal's soft edge, in pixels.</summary>
    [Export] public float RevealSoftness { get; set; } = 48f;

    /// <summary>The pause after each paragraph before the next one starts, in seconds.</summary>
    [Export] public float PauseAfterLine { get; set; } = 0.35f;

    /// <summary>How long each choice button takes to fade in, in seconds.</summary>
    [Export] public float ChoiceFade { get; set; } = 0.4f;

    /// <summary>How long after one choice button the next starts fading in, in seconds.</summary>
    [Export] public float ChoiceStagger { get; set; } = 0.12f;

    private readonly Queue<Action<Action>> _queue = new();
    private readonly List<Button> _choices = [];
    private bool _showing;

    // Counts the clears, so a step that was on show before one cannot move the queue on after it.
    private int _generation;

    // The paragraph being revealed, if any, and the pause after the last one with what it moves on to.
    private Revealing? _revealing;
    private Tween? _pauseTween;
    private Action? _paused;

    // How fast the column shows what it shows.
    private RevealPace _pace = RevealPace.Normal;

    // The choices on show wait to take the focus until the advance is let go.
    private bool _focusPending;

    // While the choice buttons fade in: the fade, and what moves the queue on once it is over.
    private Tween? _choiceTween;
    private Action? _choicesShown;

    // The End, once the story has ended on it.
    private Button? _end;

    /// <summary>The text of the button the story ends on.</summary>
    public const string EndText = "The End";

    /// <summary>The theme variation of the button the story ends on.</summary>
    public static readonly StringName EndVariation = "DialogEnd";

    /// <summary>The theme variation of lines, and the theme color of the speech in them.</summary>
    public static readonly StringName LineVariation = "DialogLine";
    public static readonly StringName SpeechColor = "speech_color";

    /// <summary>Adds a paragraph and reveals it once everything before it is shown. Connect <c>LineShown</c> here.</summary>
    public void ShowLine(int turn, DialogLineDto line) =>
        Enqueue(done => Reveal(Line(line), PauseAfterLine, () =>
        {
            EmitSignal(SignalName.LineRevealed, turn);
            done();
        }));

    /// <summary>Adds one button per choice, under the text, once it is all revealed. Connect <c>ChoicesShown</c> here.</summary>
    public void ShowChoices(int turn, string[] texts) =>
        Enqueue(done => OfferChoices(turn, texts, done));

    /// <summary>
    /// Answers with <see cref="HandedOffEventHandler"/> once everything before is revealed, showing nothing itself.
    /// Connect <c>HandOffShown</c> here.
    /// </summary>
    public void ShowHandOff(int turn) =>
        Enqueue(done =>
        {
            StopSkip();
            EmitSignal(SignalName.HandedOff, turn);
            done();
        });

    /// <summary>
    /// Closes the dialog with The End, a button under the text, once everything before it is revealed. It fades in like
    /// the choices and takes the focus the same way; pressing it raises <see cref="EndPressedEventHandler"/>, once. A
    /// debug skip stops at it. Connect <c>Ended</c> here.
    /// </summary>
    public void ShowEnd() =>
        Enqueue(done =>
        {
            StopSkip();
            OfferEnd(done);
        });

    /// <summary>
    /// Empties the column for a new dialogue: everything shown, being shown or waiting to be shown goes, without being
    /// answered. A debug skip under way runs on into the new dialogue. Connect <c>DialogueStarted</c> here.
    /// </summary>
    public void Clear()
    {
        _generation++;
        _queue.Clear();
        _showing = false;
        _revealing = null;
        _pauseTween?.Kill();
        _pauseTween = null;
        _paused = null;
        _choiceTween?.Kill();
        _choiceTween = null;
        _choicesShown = null;
        _choices.Clear();
        _end = null;
        _focusPending = false;
        // A debug skip runs on into the new dialogue, as after a screen; it already stopped at a hand-off to the map.
        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>
    /// The game's text options: how fast a paragraph is revealed as the player reads, and while they fast-forward, in
    /// pixels per second. They apply at once, to the paragraph being revealed too. Connect the dialog options'
    /// <c>TextSpeedChanged</c> here.
    /// </summary>
    public void SetTextSpeed(float reveal, float fastForward)
    {
        _pace = _pace.WithText(new TextOptions(reveal, fastForward));
        PaceTweens();
    }

    /// <summary>
    /// Finishes what is being shown now: the paragraph being revealed, the pause after it, or the choices' fade. It
    /// never picks a choice, and does nothing while nothing is being shown. Connect the advance's <c>Hurried</c> here.
    /// </summary>
    public void Hurry()
    {
        if (_revealing is { } revealing)
        {
            revealing.Edge = float.PositiveInfinity;
            Sweep(revealing);
        }
        else if (_paused is not null)
            FinishPause();
        else if (_choiceTween is not null)
            FinishChoiceFade();
    }

    /// <summary>
    /// Fast-forwards while the advance is held: paragraphs are revealed at the fast-forward speed, with shorter pauses
    /// and fades. Choices that appear meanwhile take the focus once it is let go, so the press cannot pick one. Connect
    /// the advance's <c>FastForwardChanged</c> here.
    /// </summary>
    public void SetFastForward(bool held)
    {
        _pace = _pace.Hold(held);
        PaceTweens();
        if (!_pace.HoldsFocus)
            GrantFocus();
    }

    /// <summary>
    /// A debug skip: shows everything at once, with no pauses, and picks the first of every choice, until the story
    /// offers options on the map or ends. Connect the debug skip's <c>SkipRequested</c> here.
    /// </summary>
    public void SkipToMap()
    {
        _pace = _pace.StartSkip();
        Hurry();
        if (_choices.Count > 0 && _choicesShown is null)
            Pick(_choiceTurn, 0);
    }

    private void StopSkip()
    {
        if (!_pace.Skipping)
            return;
        _pace = _pace.StopSkip();
        PaceTweens();
        EmitSignal(SignalName.SkipEnded);
    }

    /// <summary>Runs the pauses and fades on show at the pace's time scale; a skip finishes them at once.</summary>
    private void PaceTweens()
    {
        if (_pace.TimeScale <= 0f)
        {
            if (_paused is not null)
                FinishPause();
            if (_choiceTween is not null)
                FinishChoiceFade();
            return;
        }

        var speed = 1f / _pace.TimeScale;
        if (_pauseTween is not null && _pauseTween.IsValid())
            _pauseTween.SetSpeedScale(speed);
        if (_choiceTween is not null && _choiceTween.IsValid())
            _choiceTween.SetSpeedScale(speed);
    }

    /// <summary>Shows why the story stopped. Connect <c>Failed</c> here.</summary>
    public void ShowFailure(string reason) =>
        Enqueue(done =>
        {
            StopSkip();
            Reveal(Paragraph(reason, "DialogFailure"), 0f, done);
        });

    private void Enqueue(Action<Action> step)
    {
        _queue.Enqueue(step);
        ShowNext();
    }

    private void ShowNext()
    {
        if (_showing || !_queue.TryDequeue(out var step))
            return;

        _showing = true;
        var generation = _generation;
        step(() =>
        {
            if (generation != _generation)
                return;
            _showing = false;
            ShowNext();
        });
    }

    private Label Paragraph(string text, StringName variation)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ThemeTypeVariation = variation,
        };
        return AddHidden(label);
    }

    /// <summary>A line of the story: narration in the variation's own style, speech in bold and its speech color.</summary>
    private RichTextLabel Line(DialogLineDto line)
    {
        var label = new RichTextLabel
        {
            BbcodeEnabled = false,
            FitContent = true,
            ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ThemeTypeVariation = LineVariation,
            MouseFilter = MouseFilterEnum.Pass,
        };
        AddHidden(label);

        // Only known once the label is in the tree, so it sees the theme.
        var speech = label.HasThemeColor(SpeechColor) ? label.GetThemeColor(SpeechColor) : Colors.White;
        foreach (var span in line.Value.Spans)
        {
            if (!span.IsSpeech)
            {
                label.AddText(span.Text);
                continue;
            }

            label.PushColor(speech);
            label.PushBold();
            label.AddText(span.Text);
            label.Pop();
            label.Pop();
        }
        return label;
    }

    /// <summary>Adds the control to the column, hidden until it is revealed.</summary>
    private T AddHidden<T>(T control) where T : Control
    {
        if (RevealShader is not null)
        {
            var material = new ShaderMaterial { Shader = RevealShader };
            material.SetShaderParameter("edge", 0f);
            material.SetShaderParameter("softness", RevealSoftness);
            control.Material = material;
        }
        else
            control.Modulate = Colors.Transparent;
        AddChild(control);
        return control;
    }

    /// <summary>
    /// Reveals the control from top to bottom at the pace's speed, then waits <paramref name="pause"/>. The
    /// sweep runs until it has passed the control's height as laid out at that moment, read every frame: the column may
    /// lay the paragraph out after the sweep starts, and lay it out again later.
    /// </summary>
    private void Reveal(Control control, float pause, Action done)
    {
        _revealing = new Revealing(control, pause, done);
        if (_pace.Instant)
            _revealing.Edge = float.PositiveInfinity;
        Sweep(_revealing);
    }

    public override void _Process(double delta)
    {
        if (_revealing is not { } revealing)
            return;
        if (!IsInstanceValid(revealing.Control) || revealing.Control.IsQueuedForDeletion())
        {
            _revealing = null;
            return;
        }

        revealing.Edge = _pace.Instant ? float.PositiveInfinity : revealing.Edge + _pace.Speed * (float)delta;
        Sweep(revealing);
    }

    /// <summary>Shows the control down to the sweep's edge, tells how long the rest takes, and ends the reveal past it.</summary>
    private void Sweep(Revealing revealing)
    {
        var control = revealing.Control;
        var height = Mathf.Max(1f, control.Size.Y);
        var end = height + RevealSoftness;

        if (!Mathf.IsEqualApprox(height, revealing.Height))
        {
            // New, or laid out anew: how long what is left takes to appear.
            revealing.Height = height;
            EmitSignal(SignalName.ContentGrew, Mathf.Max(0f, end - revealing.Edge) / _pace.Speed);
        }

        if (revealing.Edge < end)
        {
            if (control.Material is ShaderMaterial material)
                material.SetShaderParameter("edge", revealing.Edge);
            else
                control.Modulate = new Color(1f, 1f, 1f, Mathf.Clamp(revealing.Edge / end, 0f, 1f));
            return;
        }

        // Revealed: drawn as it is from now on, so wrapping it anew later cannot hide part of it.
        _revealing = null;
        control.Material = null;
        control.Modulate = Colors.White;
        if (revealing.Pause * _pace.TimeScale <= 0f)
        {
            revealing.Done();
            return;
        }
        _paused = revealing.Done;
        _pauseTween = CreateTween();
        _pauseTween.TweenInterval(revealing.Pause);
        _pauseTween.TweenCallback(Callable.From(FinishPause));
        PaceTweens();
    }

    /// <summary>The pause after a paragraph is over, or hurried: the queue moves on, once.</summary>
    private void FinishPause()
    {
        _pauseTween?.Kill();
        _pauseTween = null;
        var paused = _paused;
        _paused = null;
        paused?.Invoke();
    }

    /// <summary>A paragraph being revealed: how far down it the sweep has come, and its height when last looked at.</summary>
    private sealed class Revealing(Control control, float pause, Action done)
    {
        public Control Control { get; } = control;
        public float Pause { get; } = pause;
        public Action Done { get; } = done;
        public float Edge { get; set; }
        public float Height { get; set; } = float.NaN;
    }

    // The turn of the choices on show.
    private int _choiceTurn;

    private async void OfferChoices(int turn, string[] texts, Action done)
    {
        _choiceTurn = turn;
        if (_pace.AutoPick && texts.Length > 0)
        {
            // A skip picks the first choice as it is shown, without showing the buttons.
            done();
            EmitSignal(SignalName.ChoicePicked, turn, 0);
            return;
        }

        for (var position = 0; position < texts.Length; position++)
        {
            var at = position;
            var button = new Button
            {
                Text = texts[position],
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Modulate = Colors.Transparent,
            };
            button.Pressed += () => Pick(turn, at);
            AddChild(button);
            _choices.Add(button);
        }

        _choicesShown = done;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_choices.Count == 0)
            return; // Picked before the fade began; the pick moved the queue on.

        if (_pace.AutoPick)
        {
            // A skip started while the buttons were being added.
            Pick(turn, 0);
            return;
        }

        var duration = ChoiceFade + ChoiceStagger * Mathf.Max(0, texts.Length - 1);
        EmitSignal(SignalName.ContentGrew, duration * _pace.TimeScale);

        _choiceTween = CreateTween().SetParallel();
        for (var position = 0; position < _choices.Count; position++)
            _choiceTween.TweenProperty(_choices[position], "modulate", Colors.White, ChoiceFade)
                .SetDelay(ChoiceStagger * position);
        _focusPending = true;
        if (!_pace.HoldsFocus)
            GrantFocus();
        _choiceTween.Chain().TweenCallback(Callable.From(FinishChoices));
        PaceTweens();
    }

    /// <summary>Adds The End under the text and fades it in; the queue moves on once it is shown.</summary>
    private void OfferEnd(Action done)
    {
        var button = new Button
        {
            Text = EndText,
            ThemeTypeVariation = EndVariation,
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
            Modulate = Colors.Transparent,
        };
        button.Pressed += () => PressEnd(button);
        AddChild(button);
        _end = button;

        EmitSignal(SignalName.ContentGrew, ChoiceFade * _pace.TimeScale);
        _choicesShown = done;
        _choiceTween = CreateTween();
        _choiceTween.TweenProperty(button, "modulate", Colors.White, ChoiceFade);
        _focusPending = true;
        if (!_pace.HoldsFocus)
            GrantFocus();
        _choiceTween.TweenCallback(Callable.From(FinishChoices));
        PaceTweens();
    }

    private void PressEnd(Button button)
    {
        if (button.Disabled || !ReferenceEquals(button, _end))
            return;
        button.Disabled = true;
        EmitSignal(SignalName.EndPressed);
    }

    /// <summary>The first choice on show, or The End, takes the focus, if it still waits for it.</summary>
    private void GrantFocus()
    {
        if (!_focusPending)
            return;
        var target = _choices.Count > 0 ? _choices[0] : _end;
        if (target is null)
            return;
        _focusPending = false;
        target.GrabFocus();
    }

    /// <summary>The choices' fade, or The End's, is hurried: every button is shown whole, and the queue moves on.</summary>
    private void FinishChoiceFade()
    {
        foreach (var button in _choices)
            button.Modulate = Colors.White;
        if (_end is not null)
            _end.Modulate = Colors.White;
        FinishChoices();
    }

    /// <summary>The choices are shown, or picked before they were: the queue moves on, once.</summary>
    private void FinishChoices()
    {
        _choiceTween?.Kill();
        _choiceTween = null;
        var shown = _choicesShown;
        _choicesShown = null;
        shown?.Invoke();
    }

    private void Pick(int turn, int position)
    {
        // The buttons go at once, so the story's answer is not waited for with choices still on show.
        foreach (var button in _choices)
            button.QueueFree();
        _choices.Clear();
        _focusPending = false;
        FinishChoices();
        EmitSignal(SignalName.ChoicePicked, turn, position);
    }
}
