#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Menu.Events;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Shows how the drive ended, once the drive's clock has decided the race. A completed drive shows a big COMPLETED
/// title, without buttons, while the arrival plays out and goes on as ever. A failed drive shows a big FAILURE dialog
/// with Restart and Exit to main menu, locks the pause menu (<see cref="PauseLockRequestedEvent"/>), and waits: the
/// drive does not finish, so a mission's story does not go on.
/// </summary>
/// <remarks>
/// <para>
/// Restart asks for the scene the drive is in again, with the very <see cref="DriveRequestedEvent"/> it started from
/// (the scene it heard in <see cref="SceneChangedEvent"/>, and the request that came with it), so the drive starts over
/// with the same distance, deadline, destination and scene to return to, and the mission waiting on it carries on once
/// it is completed. Exit to main menu asks for <see cref="StartMenuScene"/>. It asks once, whichever is pressed first.
/// The simulation is slowed to a pause (<see cref="Engine.TimeScale"/>) rather than the scene tree paused, so the
/// dialog's buttons work.
/// </para>
/// <para>
/// <c>scenes/drive_result.tscn</c> is this node with its title and dialog, wired up. Connect the driving root's
/// <c>Prepared</c> to <see cref="OnPrepared"/>, and the drive clock's <c>Completed</c> and <c>Failed</c> to
/// <see cref="OnCompleted"/> and <see cref="OnFailed"/>; every connection may be deferred. It is a bus participant, which
/// the bus finds when the scene is registered.
/// </para>
/// </remarks>
[GlobalClass]
public partial class DriveResultNode : CanvasLayer, IDomainEventConsumer, IDomainEventPublisher
{
    private int? _generation;
    private RaceState _state = RaceState.Driving;
    private string? _scenePath;
    private DriveRequestedEvent? _request;
    private bool _left;

    /// <summary>Whether the COMPLETED title shows. Connect it to the title's <c>set_visible</c>.</summary>
    [Signal] public delegate void CompletedVisibilityChangedEventHandler(bool visible);

    /// <summary>Whether the FAILURE dialog shows. Connect it to the dialog's <c>set_visible</c>.</summary>
    [Signal] public delegate void FailureVisibilityChangedEventHandler(bool visible);

    /// <summary>The FAILURE dialog came up. Connect it to the Restart button's <c>grab_focus</c>.</summary>
    [Signal] public delegate void FailureOpenedEventHandler();

    /// <summary>
    /// The scene Exit to main menu goes to. A path rather than a scene, because the start menu holds the scenes that
    /// hold this one, and a scene cannot hold the scene that holds it.
    /// </summary>
    [Export(PropertyHint.File, "*.tscn")]
    public string StartMenuScene { get; set; } = "res://scenes/start_menu.tscn";

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>How the drive ended; <see cref="RaceState.Driving"/> while it is under way.</summary>
    public RaceState State => _state;

    /// <summary>Remembers the scene the drive is in, and the request it started from, to restart it with.</summary>
    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case SceneChangedEvent changed:
                _scenePath = changed.ScenePath;
                break;
            case DriveRequestedEvent requested:
                _request = requested;
                break;
        }
    }

    /// <summary>The drive under way, with nothing shown yet. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;

        _generation = drive.Generation;
        _state = RaceState.Driving;
        EmitSignal(SignalName.CompletedVisibilityChanged, false);
        EmitSignal(SignalName.FailureVisibilityChanged, false);
    }

    /// <summary>
    /// The drive of <paramref name="generation"/> is completed: shows COMPLETED. Connect the drive clock's
    /// <c>Completed</c> here; another drive's, or one after the drive already ended, is ignored.
    /// </summary>
    public void OnCompleted(int generation)
    {
        if (!End(generation, RaceState.Completed))
            return;
        EmitSignal(SignalName.CompletedVisibilityChanged, true);
    }

    /// <summary>
    /// The drive of <paramref name="generation"/> has failed: locks the pause menu and shows the FAILURE dialog. Connect
    /// the drive clock's <c>Failed</c> here; another drive's, or one after the drive already ended, is ignored.
    /// </summary>
    public void OnFailed(int generation)
    {
        if (!End(generation, RaceState.Failed))
            return;
        Publish(new PauseLockRequestedEvent());
        EmitSignal(SignalName.FailureVisibilityChanged, true);
        EmitSignal(SignalName.FailureOpened);
    }

    /// <summary>Starts the failed drive over. Connect the Restart button's <c>pressed</c> here.</summary>
    public void Restart()
    {
        if (_state != RaceState.Failed || _left)
            return;
        if (_scenePath is not { } scene || _request is not { } request)
        {
            GD.PushWarning(
                $"{nameof(DriveResultNode)} '{Name}' does not know which drive to restart: run the drive from the main " +
                "scene. Going back to the start menu instead.");
            ExitToStartMenu();
            return;
        }

        _left = true;
        Publish(new SceneChangeRequestedEvent(scene, request));
    }

    /// <summary>Leaves the failed drive for the start menu. Connect the Exit to main menu button's <c>pressed</c> here.</summary>
    public void ExitToStartMenu()
    {
        if (_state != RaceState.Failed || _left)
            return;

        _left = true;
        Publish(new SceneChangeRequestedEvent(StartMenuScene));
    }

    private bool End(int generation, RaceState outcome)
    {
        if (_state != RaceState.Driving || _generation != generation)
            return false;
        _state = outcome;
        return true;
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
