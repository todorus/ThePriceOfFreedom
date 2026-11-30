#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Ends the drive, once the drive's clock has decided the race. When the drive is completed (the bike reached its
/// target in time) it publishes <see cref="DriveArrivedEvent"/>, then plays out the <see cref="ArrivalSequence"/> over
/// real time: it slows the whole simulation (<see cref="Engine.TimeScale"/>) to a pause, holds it, and fades the screen
/// to black through <see cref="FadeChangedEventHandler"/>. Once the screen is black it asks, once, for the drive's
/// <see cref="DriveRequestedEvent.ReturnScene"/>, or <see cref="NextScene"/> when the drive names none. When the drive
/// has failed (the time ran out) it plays the slow-down alone (<see cref="ArrivalSequence.SlowDown"/>): the simulation
/// stays paused, and the drive result waits for the player to restart or leave. Either way the time scale stays paused
/// until the scene leaves the tree, so nothing runs on, and is set back to 1 then.
/// </summary>
/// <remarks>
/// <c>scenes/arrival.tscn</c> is this node with a full-screen <see cref="ScreenFadeNode"/>, wired up. Connect the
/// driving root's <c>Prepared</c> to <see cref="OnPrepared"/>, and the drive clock's <c>Completed</c> and <c>Failed</c>
/// to <see cref="OnCompleted"/> and <see cref="OnFailed"/>; every connection may be deferred. Its layer is above the
/// HUD's, so the fade covers it.
/// </remarks>
[GlobalClass]
public partial class ArrivalNode : CanvasLayer, IDomainEventPublisher, IDomainEventConsumer
{
    private Drive? _drive;
    private string? _returnScene;
    private ulong? _arrivedAt;
    private RaceState _outcome = RaceState.Driving;
    private ulong _tickedAt;
    private float _elapsed;
    private float _fade;
    private bool _requested;

    /// <summary>How far the screen has faded to black, from 0 to 1. Connect it to the fade's <c>OnFadeChanged</c>.</summary>
    [Signal] public delegate void FadeChangedEventHandler(float fade);

    /// <summary>
    /// The scene to go on to once the screen is black, unless the drive asked to return to another. A path rather than a scene, because the menu that opens the
    /// drive is where it goes back to, and a scene cannot hold the scene that holds it.
    /// </summary>
    [Export(PropertyHint.File, "*.tscn")]
    public string NextScene { get; set; } = "res://scenes/start_menu.tscn";

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>Remembers where the drive asked to go back to.</summary>
    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is DriveRequestedEvent { ReturnScene: { Length: > 0 } returnScene })
            _returnScene = returnScene;
    }

    /// <summary>Whether the drive is over and its ending is playing out: an arrival, or a failure's slow-down.</summary>
    public bool Arriving => _arrivedAt is not null;

    /// <summary>How the drive ended; <see cref="RaceState.Driving"/> while it is under way.</summary>
    public RaceState Outcome => _outcome;

    /// <summary>The drive whose target to watch for. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;

        _drive = drive;
        if (Arriving)
            Engine.TimeScale = 1;
        _arrivedAt = null;
        _outcome = RaceState.Driving;
        _requested = false;
        Fade(0);
    }

    /// <summary>
    /// The drive, changed: a detour taken pushes the target back. Connect the driving root's <c>RouteChanged</c> here;
    /// it may be deferred, and a version older than the one watched is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is { } drive && drive.Updates(_drive))
            _drive = drive;
    }

    /// <summary>
    /// The drive of <paramref name="generation"/> is completed: the bike arrived in time. Connect the drive clock's
    /// <c>Completed</c> here; another drive's, or one after the drive already ended, is ignored.
    /// </summary>
    public void OnCompleted(int generation)
    {
        if (!End(generation, RaceState.Completed))
            return;
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new DriveArrivedEvent(_drive!.Distance) });
    }

    /// <summary>
    /// The drive of <paramref name="generation"/> has failed: the time ran out. Connect the drive clock's <c>Failed</c>
    /// here; another drive's, or one after the drive already ended, is ignored.
    /// </summary>
    public void OnFailed(int generation) => End(generation, RaceState.Failed);

    private bool End(int generation, RaceState outcome)
    {
        if (Arriving || _drive is not { } drive || drive.Generation != generation)
            return false;

        _outcome = outcome;
        _arrivedAt = Godot.Time.GetTicksUsec();
        _tickedAt = _arrivedAt.Value;
        _elapsed = 0;
        return true;
    }

    public override void _Process(double delta)
    {
        // The process delta is scaled by the time this node slows down, so it follows the wall clock instead, from
        // frame to frame, so the time the game spends paused is not counted.
        if (_arrivedAt is null || _drive is not { } drive)
            return;

        var now = Godot.Time.GetTicksUsec();
        _elapsed += (now - _tickedAt) / 1_000_000f;
        _tickedAt = now;
        var frame = _outcome == RaceState.Completed
            ? ArrivalSequence.At(_elapsed, drive.Settings.Arrival)
            : ArrivalSequence.SlowDown(_elapsed, drive.Settings.Arrival);
        Engine.TimeScale = frame.TimeScale;
        Fade(frame.Fade);

        if (!frame.Finished || _requested)
            return;
        _requested = true;
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new SceneChangeRequestedEvent(_returnScene ?? NextScene) });
    }

    public override void _Notification(int what)
    {
        // The pause menu stopped the game: the arrival goes on from where it was, not from the wall clock.
        if (what == NotificationUnpaused)
            _tickedAt = Godot.Time.GetTicksUsec();
    }

    public override void _ExitTree()
    {
        if (Arriving)
            Engine.TimeScale = 1;
    }

    private void Fade(float fade)
    {
        if (fade == _fade)
            return;
        _fade = fade;
        EmitSignal(SignalName.FadeChanged, fade);
    }
}
