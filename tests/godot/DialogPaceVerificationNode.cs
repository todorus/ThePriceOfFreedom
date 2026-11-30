#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Dialog.Dto;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Dialog.Nodes;

/// <summary>
/// Checks the dialog's pace with a real column, advance and simulated input: the reading speed from the text options,
/// a tap of Accept or a click that hurries a line, a hold that fast-forwards, choices that wait for the focus until the
/// hold is let go, and an advance that does nothing while the dialog is not in use. Pass <c>-- --deferred</c> to
/// connect every signal deferred.
/// </summary>
public partial class DialogPaceVerificationNode : Node
{
    private const string Text =
        "The rain had not stopped for three days. Neon bled across the wet asphalt, and somewhere below the overpass a " +
        "siren wound up and died again. You checked the package under your jacket: still dry, still sealed, still heavy " +
        "with whatever it was nobody wanted you to know.";

    private DialogColumnNode _column = null!;
    private DialogAdvanceNode _advance = null!;
    private PanelContainer _panel = null!;
    private readonly List<int> _revealed = [];
    private readonly List<(int Turn, int Position)> _picked = [];
    private readonly List<string> _signals = [];
    private int _turn;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        var deferred = OS.GetCmdlineUserArgs().Contains("--deferred");
        try
        {
            Build(deferred);
            await Frames(3);
            await CheckReadingSpeed();
            await CheckTapHurries();
            await CheckClickHurries();
            await CheckHoldFastForwards();
            await CheckHeldChoicesWaitForFocus();
            await CheckInactive();
            await CheckSkip();
            GD.Print($"DIALOG PACE VERIFICATION PASSED ({(deferred ? "deferred" : "direct")} connections): lines are revealed at the options' reading speed and follow a change mid-line; a tap of Accept or a click hurries a line; a hold fast-forwards at the options' fast-forward speed and stops when let go; choices shown during a hold take the focus only once it is let go, then Accept picks; nothing happens while the dialog is not in use; the debug skip shows lines at once, picks the first choice and stops at the hand-off and at the end.");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private void Build(bool deferred)
    {
        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new PanelContainer { Position = new Vector2(100, 50), Size = new Vector2(480, 560) };
        layer.AddChild(_panel);
        var scroll = new DialogScrollNode { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(scroll);
        _column = new DialogColumnNode
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            RevealShader = GD.Load<Shader>("res://src/dialog/nodes/reveal.gdshader"),
        };
        scroll.AddChild(_column);
        _advance = new DialogAdvanceNode();
        AddChild(_advance);

        var flags = deferred ? (uint)ConnectFlags.Deferred : 0u;
        _column.Connect(DialogColumnNode.SignalName.LineRevealed, Callable.From<int>(turn => _revealed.Add(turn)), flags);
        _column.Connect(DialogColumnNode.SignalName.ChoicePicked, Callable.From<int, int>((turn, position) => _picked.Add((turn, position))), flags);
        _column.Connect(DialogColumnNode.SignalName.HandedOff, Callable.From<int>(turn => _signals.Add($"handoff {turn}")), flags);
        _column.Connect(DialogColumnNode.SignalName.SkipEnded, Callable.From(() => _signals.Add("skip ended")), flags);
        _panel.Connect(Control.SignalName.GuiInput, new Callable(_advance, nameof(DialogAdvanceNode.OnGuiInput)), flags);
        _advance.Connect(DialogAdvanceNode.SignalName.Hurried, new Callable(_column, nameof(DialogColumnNode.Hurry)), flags);
        _advance.Connect(DialogAdvanceNode.SignalName.FastForwardChanged, new Callable(_column, nameof(DialogColumnNode.SetFastForward)), flags);
        _advance.SetActive(true);
    }

    private async Task Frames(int count = 2)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Seconds(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private static DialogLineDto Line(string text) =>
        new() { Value = new DialogLine(null, ImmutableList.Create(new LineSpan(text, false))) };

    private int ShowLine()
    {
        var turn = ++_turn;
        _column.ShowLine(turn, Line(Text));
        return turn;
    }

    /// <summary>Waits until the line of <paramref name="turn"/> is revealed, and gives how long it took, in seconds.</summary>
    private async Task<double> Revealed(int turn, double timeout = 20)
    {
        var start = Time.GetTicksMsec();
        while (!_revealed.Contains(turn))
        {
            Check((Time.GetTicksMsec() - start) / 1000.0 < timeout, $"the line of turn {turn} was not revealed within {timeout} s");
            await Frames(1);
        }
        await Seconds(0.5); // The pause after the line, so the next one starts on an idle column.
        return (Time.GetTicksMsec() - start) / 1000.0;
    }

    private static InputEventKey Enter(bool pressed) =>
        new() { Keycode = Key.Enter, PhysicalKeycode = Key.Enter, Pressed = pressed };

    private InputEventMouseButton Click(bool pressed)
    {
        var position = _panel.GetGlobalRect().GetCenter();
        return new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = position, GlobalPosition = position };
    }

    private async Task Tap(Func<bool, InputEvent> input)
    {
        Input.ParseInputEvent(input(true));
        await Frames(2);
        Input.ParseInputEvent(input(false));
        await Frames(2);
    }

    private async Task CheckReadingSpeed()
    {
        _column.SetTextSpeed(400f, 2000f);
        var fast = await Revealed(ShowLine());

        _column.SetTextSpeed(90f, 720f);
        var turn = ShowLine();
        await Seconds(0.3);
        Check(!_revealed.Contains(turn), "a line at 90 px/s is still being revealed after 0.3 s");
        _column.SetTextSpeed(1000f, 2000f);
        var rest = await Revealed(turn);
        Check(fast < 2.5 && rest < 1.5, $"lines follow the options' reading speed, mid-line too: {fast:0.00} s at 400 px/s, {rest:0.00} s for the rest at 1000 px/s");

        _column.SetTextSpeed(90f, 720f);
    }

    /// <summary>The paragraph shown last: whole once it no longer carries the reveal's material.</summary>
    private bool LastShownWhole() => _column.GetChildren().OfType<RichTextLabel>().Last().Material is null;

    private async Task CheckTapHurries() => await CheckHurry(Enter, "a tap of Enter");

    private async Task CheckClickHurries() => await CheckHurry(Click, "a click on the panel");

    /// <summary>
    /// One tap shows the paragraph whole at once; the story is answered after the pause that follows it, and a second
    /// tap in that pause answers it at once.
    /// </summary>
    private async Task CheckHurry(Func<bool, InputEvent> input, string what)
    {
        var turn = ShowLine();
        await Seconds(0.2);
        Check(!LastShownWhole() && !_revealed.Contains(turn), $"the line is still being revealed before {what}");
        await Tap(input);
        Check(LastShownWhole(), $"{what} shows the line whole at once");
        Check(!_revealed.Contains(turn), $"after {what} the line is answered only after its pause");
        await Tap(input);
        await Frames(2);
        Check(_revealed.Contains(turn), $"{what} in the pause after the line answers it at once");
        Check(_picked.Count == 0, $"{what} picks nothing");
        await Seconds(0.5);
    }

    private async Task CheckHoldFastForwards()
    {
        Input.ParseInputEvent(Enter(true));
        await Seconds(AdvancePress.DefaultHoldDelay + 0.15);

        // Lines shown while the advance is held run at the fast-forward speed, 8 times the reading speed.
        var held = await Revealed(ShowLine());
        Input.ParseInputEvent(Enter(false));
        await Frames(3);
        var normal = await Revealed(ShowLine());
        Check(held * 3 < normal, $"a hold fast-forwards: {held:0.00} s held against {normal:0.00} s at the reading speed");
    }

    private async Task CheckHeldChoicesWaitForFocus()
    {
        Input.ParseInputEvent(Enter(true));
        await Seconds(AdvancePress.DefaultHoldDelay + 0.15);
        var turn = ++_turn;
        _column.ShowChoices(turn, ["Deliver it", "Open it"]);
        await Seconds(0.3);
        var buttons = _column.GetChildren().OfType<Button>().ToList();
        Check(buttons.Count == 2, $"the choices are shown, found {buttons.Count}");
        Check(GetViewport().GuiGetFocusOwner() is null, "a choice shown during a hold does not take the focus");
        Check(_picked.Count == 0, "the held press picks nothing");

        Input.ParseInputEvent(Enter(false));
        await Frames(3);
        Check(GetViewport().GuiGetFocusOwner() == buttons[0], "once the hold is let go, the first choice takes the focus");

        await Tap(Enter);
        await Frames(2);
        Check(_picked.SequenceEqual([(turn, 0)]), $"Enter then picks the focused choice, picked: {string.Join(", ", _picked)}");
        _picked.Clear();
        await Frames(2);
    }

    private async Task CheckInactive()
    {
        _advance.SetActive(false);
        var turn = ShowLine();
        await Seconds(0.1);
        await Tap(Enter);
        await Tap(Click);
        await Frames(2);
        Check(!_revealed.Contains(turn), "the advance does nothing while the dialog is not in use");
        _advance.SetActive(true);
        await Revealed(turn);
    }

    private async Task CheckSkip()
    {
        _column.Clear();
        _signals.Clear();
        var first = ShowLine();
        await Seconds(0.1);
        _column.SkipToMap();
        await Frames(3);
        Check(_revealed.Contains(first), "a skip reveals the line on show at once");

        var second = ShowLine();
        await Frames(3);
        Check(_revealed.Contains(second), "a skip reveals every next line at once");

        var choices = ++_turn;
        _column.ShowChoices(choices, ["First", "Second"]);
        await Frames(3);
        Check(_picked.SequenceEqual([(choices, 0)]), $"a skip picks the first choice, picked: {string.Join(", ", _picked)}");

        var third = ShowLine();
        var handOff = ++_turn;
        _column.ShowHandOff(handOff);
        await Frames(3);
        Check(_revealed.Contains(third), "a skip goes on after a choice");
        Check(_signals.SequenceEqual(["skip ended", $"handoff {handOff}"]), $"the skip stops at the hand-off, signals: {string.Join(", ", _signals)}");

        _column.Clear();
        var after = ShowLine();
        await Seconds(0.2);
        Check(!_revealed.Contains(after), "after the hand-off, lines are revealed at the reading speed again");
        await Revealed(after);

        _signals.Clear();
        _column.SkipToMap();
        _column.ShowEnd();
        await Frames(3);
        Check(_signals.SequenceEqual(["skip ended"]), $"the skip stops at the end, signals: {string.Join(", ", _signals)}");
    }
}
