#nullable enable

using System;
using System.Collections.Immutable;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Credits.Authoring;
using InteractiveFiction.Credits.Dto;
using InteractiveFiction.Credits.Events;
using InteractiveFiction.Credits.Models;
using InteractiveFiction.Music.Events;
using InteractiveFiction.Music.Models;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>
/// The credits that close the story: the root of <c>scenes/credits/credits_screen.tscn</c>. Pressing The End opens it
/// (<see cref="Open"/>). It fades in with the game's title and the credits' own track, shows each person's page in
/// turn, fades out, and asks for the start menu. Accept or a click while the credits show skips to the fade-out. In a
/// scene of its own, such as <c>scenes/credits/credits.tscn</c>, <see cref="OpenOnSetup"/> opens it as the scene comes
/// in.
/// </summary>
/// <remarks>
/// <para>
/// What it does follows its <see cref="CreditsSequence"/>, so it opens once and leaves once, whatever order or timing
/// its signals arrive in. It starts hidden.
/// </para>
/// <para>
/// In its scene: <see cref="TitleChangedEventHandler"/> → the title's <c>Label.set_text</c>,
/// <see cref="SubtitleChangedEventHandler"/> → the subtitle's <c>Label.set_text</c>,
/// <see cref="PeopleChangedEventHandler"/> → the list's <c>CreditsListNode.ShowCredits</c>, the roll's
/// <c>CreditsRollNode.ShowCredits</c> and the voice's <c>CreditVoiceNode.ShowCredits</c>,
/// <see cref="OpenedEventHandler"/> → <c>AnimationPlayer.play</c> with <c>"open"</c>,
/// <see cref="RollStartedEventHandler"/> → <c>CreditsRollNode.Start</c>,
/// <see cref="ClosingEventHandler"/> → <c>AnimationPlayer.play</c> with <c>"close"</c> and the voice's
/// <c>CreditVoiceNode.Silence</c>, <c>CreditsRollNode.CreditShown</c> → <see cref="OnCreditShown"/>,
/// <c>AnimationPlayer.animation_finished</c> → <see cref="OnAnimationFinished"/> and
/// <c>CreditsRollNode.Finished</c> → <see cref="OnRollFinished"/>. A bus publisher, so the bus wires it.
/// </para>
/// </remarks>
[GlobalClass]
public partial class CreditsScreenNode : Control, IDomainEventPublisher
{
    private static readonly StringName AcceptAction = "ui_accept";

    /// <summary>The game's title.</summary>
    [Signal] public delegate void TitleChangedEventHandler(string title);

    /// <summary>The line under the title.</summary>
    [Signal] public delegate void SubtitleChangedEventHandler(string subtitle);

    /// <summary>Everyone in the credits, a page each, in order.</summary>
    [Signal] public delegate void PeopleChangedEventHandler(CreditsDto people);

    /// <summary>The credits open: fade them in. Connect it to <c>AnimationPlayer.play</c> with <see cref="OpenAnimation"/>.</summary>
    [Signal] public delegate void OpenedEventHandler();

    /// <summary>The fade-in is over: roll. Connect it to <c>CreditsRollNode.Start</c>.</summary>
    [Signal] public delegate void RollStartedEventHandler();

    /// <summary>The credits are over: fade them out. Connect it to <c>AnimationPlayer.play</c> with <see cref="CloseAnimation"/>.</summary>
    [Signal] public delegate void ClosingEventHandler();

    /// <summary>What the credits show: <c>res://content/credits/credits.tres</c>.</summary>
    [ExportCategory("Credits")]
    [Export] public CreditsResource? Credits { get; set; }

    /// <summary>The animation that fades the credits in.</summary>
    [ExportCategory("Animations")]
    [Export] public StringName OpenAnimation { get; set; } = "open";

    /// <summary>The animation that fades the credits out.</summary>
    [Export] public StringName CloseAnimation { get; set; } = "close";

    /// <summary>
    /// The scene the credits leave for. A path rather than a scene, because the start menu holds the scenes that hold
    /// the credits, and a scene cannot hold the scene that holds it.
    /// </summary>
    [ExportCategory("Leaving")]
    [Export(PropertyHint.File, "*.tscn")]
    public string StartMenuScene { get; set; } = "res://scenes/start_menu.tscn";

    /// <summary>
    /// Whether the credits open by themselves once their scene is wired to the bus, as in
    /// <c>scenes/credits/credits.tscn</c>, which the start menu opens. Off on the city map, where The End opens them.
    /// </summary>
    [ExportCategory("Opening")]
    [Export] public bool OpenOnSetup { get; set; }

    /// <summary>The id the credits' track plays under on the music's <c>background</c> channel.</summary>
    public const string MusicClip = "credits";

    private CreditsSequence _sequence = CreditsSequence.Hidden;
    private ImmutableList<Credit> _people = [];

    public event Action<DomainEventDto>? EmitDomainEvent;

    public override void _Ready() => Visible = false;

    /// <summary>The scene is wired to the bus: open the credits if they open by themselves.</summary>
    public void OnBusSetup()
    {
        if (OpenOnSetup)
            Open();
    }

    /// <summary>The player pressed The End: fade the credits in. Connect the dialog column's <c>EndPressed</c> here.</summary>
    public void Open() => Do(_sequence.Open);

    /// <summary>The screen's animation has finished. Connect the scene's <c>AnimationPlayer.animation_finished</c> here.</summary>
    public void OnAnimationFinished(StringName animation)
    {
        if (animation == OpenAnimation)
            Do(_sequence.OnOpened);
        else if (animation == CloseAnimation)
            Do(_sequence.OnClosed);
    }

    /// <summary>
    /// A credit's page has come into place (counting from 0), so telemetry shows who was on show and when. Connect the
    /// roll's <c>CreditShown</c> here.
    /// </summary>
    public void OnCreditShown(int credit)
    {
        if (credit >= 0 && credit < _people.Count)
            Publish(new CreditShownEvent(credit + 1, _people[credit].Name));
    }

    /// <summary>The last credit has held. Connect the roll's <c>Finished</c> here.</summary>
    public void OnRollFinished() => Do(_sequence.OnRolled);

    /// <summary>Accept or a click while the credits show cuts them short.</summary>
    public override void _Input(InputEvent @event)
    {
        if (_sequence.Stage != CreditsStage.Rolling)
            return;
        if (!@event.IsActionPressed(AcceptAction) &&
            @event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            return;

        GetViewport().SetInputAsHandled();
        Do(_sequence.Skip);
    }

    private void Do(Func<(CreditsSequence, CreditsStep)> step)
    {
        // Decided before acting: a deferred or synchronous answer may come back before the signal returns.
        (_sequence, var next) = step();
        switch (next)
        {
            case CreditsStep.Open:
                Reveal();
                break;
            case CreditsStep.Roll:
                EmitSignal(SignalName.RollStarted);
                break;
            case CreditsStep.Close:
                EmitSignal(SignalName.Closing);
                break;
            case CreditsStep.Leave:
                Publish(new CreditsEndedEvent(_sequence.Skipped));
                Publish(new SceneChangeRequestedEvent(StartMenuScene));
                break;
        }
    }

    private void Reveal()
    {
        var reading = Credits?.ToCredits() ?? GameCredits.Of("", "", []);
        if (Credits is null)
            GD.PushWarning($"{Name}: no credits resource, so the credits are empty.");
        foreach (var warning in reading.Warnings)
            GD.PushWarning($"{Name}: {warning}");

        _people = reading.Credits.People;
        var people = new CreditsDto { Value = Pages(reading) };
        var music = Credits?.Music;
        if (Credits is not null && music is null)
            GD.PushWarning($"{Name}: the credits have no music, so what plays goes on.");

        // The End keeps the focus otherwise, and Accept would press it again behind the credits.
        GetViewport().GuiReleaseFocus();
        Visible = true;
        EmitSignal(SignalName.TitleChanged, reading.Credits.Title);
        EmitSignal(SignalName.SubtitleChanged, reading.Credits.Subtitle);
        EmitSignal(SignalName.PeopleChanged, people);
        EmitSignal(SignalName.Opened);
        Publish(new CreditsShownEvent());
        if (music is not null)
            Publish(new MusicPlayRequestedEvent(MusicChannels.Background, MusicClip, music));
    }

    /// <summary>A page per person kept, with the pairs the designer gave them, the sides swapping each time.</summary>
    private ImmutableList<CreditDto> Pages(CreditsReading reading)
    {
        var authored = Credits?.People;
        return reading.Credits.People.Select((credit, position) =>
        {
            var source = authored is not null && position < reading.Sources.Count ? authored[reading.Sources[position]] : null;
            return new CreditDto
            {
                Value = credit,
                Pairs = source?.Pairs
                    .Where(pair => pair is not null)
                    .Select(pair => new CreditPairDto
                    {
                        Image = pair.Image,
                        Sound = pair.Sound,
                        MinimumSeconds = pair.MinimumSeconds,
                        Delay = pair.Delay,
                    })
                    .ToImmutableList() ?? [],
                Mirrored = GameCredits.IsMirrored(position),
            };
        }).ToImmutableList();
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
