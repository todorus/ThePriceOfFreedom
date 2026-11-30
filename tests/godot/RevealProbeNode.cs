#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Dialog.Dto;
using InteractiveFiction.Dialog.Models;
using InteractiveFiction.Dialog.Nodes;

/// <summary>
/// Checks that every dialog paragraph fades in completely, whenever in the frame it arrives
/// (see <c>src/dialog/docs/reveal-cut-off.md</c>).
/// </summary>
/// <remarks>
/// Rebuilds the city map's dialog panel (theme, scroll, margin, column with the reveal shader) and drives it the way
/// <c>DialogNode</c> does. The next line arrives as soon as the column reports the previous one revealed. After a
/// <c>[Continue]</c> choice, the story's next line arrives as soon as the column reports the pick. The pick is a real
/// key press (<c>ui_accept</c> through <see cref="Input.ParseInputEvent"/>) after a random, seeded wait, so it is
/// handled where the game handles input (before the frame's physics ticks and process), at any phase of the ticks.
///
/// It checks that:
/// - each paragraph is fully shown when the column reports it revealed;
/// - the view is at the bottom when Continue is pressed, also when a choice follows a choice;
/// - every paragraph is still fully shown at the end, after the panel was narrowed partway through so revealed
///   paragraphs wrap anew (as when the scroll bar appears or the window is resized).
///
/// Run with <c>--fixed-fps 60</c> and <c>--fixed-fps 144</c>. Physics stays at 60 ticks per second unless
/// <c>-- --physics-tps N</c> is given. <c>-- --deferred</c> connects <c>LineRevealed</c> and <c>ChoicePicked</c>
/// deferred. Success prints <c>REVEAL VERIFICATION PASSED</c>; a failure exits with 1. See <c>tests/godot/README.md</c>.
/// </remarks>
public partial class RevealProbeNode : Control
{
    private static readonly string[] Narration =
    [
        "In a boardroom on the other end of the city, a man in a grey suit slams his fist on the table. The coffee cups jump.",
        "High above the water, the boardroom of Kinashi Tower smells of coffee and disinfectant. Father sits beneath a blanket.",
        "No one reaches for the old man's untouched coffee. No one concedes, and the rain keeps falling on the glass.",
        "Your phone buzzes over the Garage's workbench. Three private summons. Three promises to save the city.",
    ];

    private const string Speech = "\"Do you have any idea how much I've had to sink into covering this up!\"";
    private const int Rounds = 40;
    private const int NarrowAtRound = Rounds / 2;

    private sealed record Paragraph(int Turn, string Path, RichTextLabel Label)
    {
        public bool ShownWhenRevealed;
    }

    private PanelContainer _panel = null!;
    private DialogScrollNode _scroll = null!;
    private DialogColumnNode _column = null!;
    private readonly List<Paragraph> _paragraphs = [];
    private readonly List<string> _failures = [];
    private readonly RandomNumberGenerator _random = new() { Seed = 7 };
    private int _turn;
    private int _round;
    private bool _pressPending;
    private int _waitFrames = -1;
    private string _path = "";
    private bool _secondChoice;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var args = OS.GetCmdlineUserArgs();
        var tps = Array.IndexOf(args, "--physics-tps");
        if (tps >= 0)
            Engine.PhysicsTicksPerSecond = int.Parse(args[tps + 1]);
        var deferred = Array.IndexOf(args, "--deferred") >= 0;

        _panel = new PanelContainer
        {
            Theme = GD.Load<Theme>("res://content/ui/dialog_theme.tres"),
            AnchorLeft = 0.6f, AnchorRight = 1f, AnchorBottom = 1f,
            GrowHorizontal = GrowDirection.Begin, GrowVertical = GrowDirection.Both,
        };
        AddChild(_panel);
        _scroll = new DialogScrollNode { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        _panel.AddChild(_scroll);
        var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 32);
        foreach (var side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", 48);
        _scroll.AddChild(margin);
        _column = new DialogColumnNode
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            RevealShader = GD.Load<Shader>("res://src/dialog/nodes/reveal.gdshader"),
        };
        margin.AddChild(_column);

        var flags = deferred ? (uint)ConnectFlags.Deferred : 0u;
        _column.ChildEnteredTree += OnChildEntered;
        _column.Connect(DialogColumnNode.SignalName.ContentGrew,
            new Callable(_scroll, nameof(DialogScrollNode.OnContentGrew)));
        _column.Connect(DialogColumnNode.SignalName.LineRevealed, Callable.From<int>(OnLineRevealed), flags);
        _column.Connect(DialogColumnNode.SignalName.ChoicePicked, Callable.From<int, int>(OnChoicePicked), flags);

        GD.Print($"REVEAL start: physics {Engine.PhysicsTicksPerSecond} tps, deferred {deferred}, args {string.Join(' ', OS.GetCmdlineArgs())}");
        // Let the first frame pass, so the first line is not added during scene setup.
        GetTree().CreateTimer(0.2).Timeout += StartRound;
    }

    // ---- The "story": a round is a narration paragraph, a speech paragraph and a [Continue] choice.

    private void StartRound()
    {
        if (_round >= Rounds)
        {
            GetTree().CreateTimer(0.5).Timeout += Report;
            return;
        }
        if (_round == NarrowAtRound)
            _panel.AnchorLeft = 0.7f; // Revealed paragraphs wrap anew, most of them onto more lines.
        ShowLine(Narration[_round % Narration.Length], _round == 0 ? "start" : "after Continue (input)");
    }

    private void ShowLine(string text, string path)
    {
        _path = path;
        var spans = ImmutableList.Create(new LineSpan(text, text.StartsWith('"')));
        _column.ShowLine(_turn++, new DialogLineDto { Value = new DialogLine(null, spans) });
    }

    private void OnLineRevealed(int turn)
    {
        var paragraph = _paragraphs.Single(p => p.Turn == turn);
        paragraph.ShownWhenRevealed = FullyShown(paragraph.Label);
        if (!paragraph.ShownWhenRevealed)
            _failures.Add($"turn {turn} ({paragraph.Path}) was reported revealed but is not fully shown: {Describe(paragraph.Label)}");

        // Like the presenter and the story: the next line comes back as the column reports this one.
        if (_paragraphs.Count(p => p.Turn <= turn) % 2 == 1)
            ShowLine(Speech, "after LineRevealed (tween callback)");
        else
            _column.ShowChoices(_turn++, ["Continue"]);
    }

    private void OnChoicePicked(int turn, int position)
    {
        // Every fourth round the story offers a second choice straight after the first, with no line between, so the
        // buttons are added from input too.
        if (_round % 4 == 3 && !_secondChoice)
        {
            _secondChoice = true;
            _column.ShowChoices(_turn++, ["Continue", "Ask about the coffee", "Leave"]);
            return;
        }
        _secondChoice = false;
        _round++;
        StartRound();
    }

    private void OnChildEntered(Node node)
    {
        if (node is RichTextLabel label)
            _paragraphs.Add(new Paragraph(_turn - 1, _path, label));
    }

    public override void _Process(double delta)
    {
        // Press Continue with a real key press once every button is fully shown and the first has the focus.
        var buttons = _column.GetChildren().OfType<Button>().ToList();
        var button = buttons.FirstOrDefault();
        if (button is null || _pressPending || buttons.Any(b => b.Modulate.A < 1f) || !button.HasFocus())
            return;
        // A player reads before pressing: wait a random number of frames, so the press lands at any phase of the
        // physics ticks.
        if (_waitFrames < 0)
            _waitFrames = _random.RandiRange(5, 30);
        if (_waitFrames-- > 0)
            return;
        _waitFrames = -1;

        var bar = _scroll.GetVScrollBar();
        var bottom = (int)Mathf.Max(0, bar.MaxValue - bar.Page);
        if (_scroll.ScrollVertical < bottom - 1)
            _failures.Add($"round {_round}: the view is at {_scroll.ScrollVertical}, not at the bottom ({bottom}), when Continue is pressed");

        _pressPending = true;
        Input.ParseInputEvent(new InputEventAction { Action = "ui_accept", Pressed = true });
        Input.ParseInputEvent(new InputEventAction { Action = "ui_accept", Pressed = false });
        button.TreeExiting += () => _pressPending = false;
    }

    /// <summary>Opaque, and either drawn without the reveal or with its edge past the paragraph's whole height.</summary>
    private bool FullyShown(Control label)
    {
        if (label.Modulate.A < 0.999f)
            return false;
        if (label.Material is not ShaderMaterial material)
            return true;
        return material.GetShaderParameter("edge").AsSingle() >= label.Size.Y + _column.RevealSoftness;
    }

    private static string Describe(Control label) =>
        $"height {label.Size.Y:0.#}, alpha {label.Modulate.A:0.##}, " +
        (label.Material is ShaderMaterial material ? $"reveal edge {material.GetShaderParameter("edge").AsSingle():0.#}" : "no reveal material");

    private void Report()
    {
        foreach (var p in _paragraphs.Where(p => !FullyShown(p.Label)))
            _failures.Add($"turn {p.Turn} ({p.Path}) is not fully shown at the end: {Describe(p.Label)}");

        foreach (var group in _paragraphs.GroupBy(p => p.Path))
            GD.Print($"REVEAL SUMMARY {group.Key,-36}: {group.Count(p => !p.ShownWhenRevealed)} of {group.Count()} cut off when revealed, " +
                     $"{group.Count(p => !FullyShown(p.Label))} at the end");

        if (_paragraphs.Count != Rounds * 2)
            _failures.Add($"{_paragraphs.Count} paragraphs were shown, not {Rounds * 2}");

        if (_failures.Count > 0)
        {
            foreach (var failure in _failures)
                GD.PushError(failure);
            GD.Print($"REVEAL VERIFICATION FAILED: {_failures.Count} failures");
            VerificationExit.Quit(this, 1);
            return;
        }
        GD.Print($"REVEAL VERIFICATION PASSED: {_paragraphs.Count} paragraphs fully shown when revealed and after the panel narrowed, view at the bottom at every Continue.");
        VerificationExit.Quit(this);
    }
}
