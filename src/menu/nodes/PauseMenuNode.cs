#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Menu.Events;
using InteractiveFiction.Menu.Models;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// The pause menu of the story and the drive: <c>scenes/pause_menu.tscn</c>, which the city map and the driving scene
/// instance. The <c>pause</c> action (Esc, the controller's Options button) pauses the game and shows Resume, Options
/// and Exit to start menu; the same action resumes it, from the menu and from the options screen.
/// </summary>
/// <remarks>
/// <para>
/// It always processes, so it hears the player while the scene tree is paused, and pauses the tree itself
/// (<see cref="SceneTree.Paused"/>). What it does follows <see cref="PauseMenu"/>: <c>ui_cancel</c> (Esc, controller B)
/// on the menu resumes, and the options screen, a child of this node, takes its own <c>ui_cancel</c> first to go back
/// to the menu. It publishes <see cref="GamePausedEvent"/> and <see cref="GameResumedEvent"/>, so telemetry shows the
/// pauses.
/// </para>
/// <para>
/// Exit asks for <see cref="StartMenuScene"/> and keeps the game paused, so the scene does not run on while it is
/// replaced; the tree is unpaused once this node leaves it. The start menu is a path rather than a scene because the
/// start menu holds the scenes that hold this menu, and a scene cannot hold the scene that holds it.
/// </para>
/// <para>
/// The focus the game had when it paused, such as a dialog choice, is given back when it resumes.
/// </para>
/// <para>
/// A <see cref="PauseLockRequestedEvent"/>, such as a failed drive's, locks the menu (<see cref="PauseMenu.Lock"/>): the
/// <c>pause</c> action no longer opens it, for as long as this scene lasts. It is a bus participant, so it needs no
/// connection for it.
/// </para>
/// </remarks>
public partial class PauseMenuNode : CanvasLayer, IDomainEventPublisher, IDomainEventConsumer
{
    private static readonly StringName PauseAction = "pause";
    private static readonly StringName CancelAction = "ui_cancel";

    /// <summary>Whether the menu's buttons show. Connect it to the menu's <c>set_visible</c>.</summary>
    [Signal] public delegate void MenuVisibilityChangedEventHandler(bool visible);

    /// <summary>The game paused and the menu shows. Connect it to the Resume button's <c>grab_focus</c>.</summary>
    [Signal] public delegate void MenuOpenedEventHandler();

    /// <summary>The player chose Options. Connect it to the options screen's <c>Open</c>.</summary>
    [Signal] public delegate void OptionsOpenedEventHandler();

    /// <summary>The game resumed from the options screen. Connect it to the options screen's <c>Close</c>.</summary>
    [Signal] public delegate void OptionsClosingEventHandler();

    /// <summary>The options screen closed and the menu shows again. Connect it to the Options button's <c>grab_focus</c>.</summary>
    [Signal] public delegate void ReturnedFromOptionsEventHandler();

    /// <summary>The scene Exit to start menu goes to.</summary>
    [Export(PropertyHint.File, "*.tscn")]
    public string StartMenuScene { get; set; } = "res://scenes/start_menu.tscn";

    private PauseMenu _menu = PauseMenu.Running;
    private bool _pausedTree;
    private Control? _focusBeforePause;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>Where the menu is.</summary>
    public PauseState State => _menu.State;

    /// <summary>Whether the menu no longer opens.</summary>
    public bool Locked => _menu.Locked;

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    /// <summary>Locks the menu when asked to.</summary>
    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is PauseLockRequestedEvent)
            _menu = _menu.Lock();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed(PauseAction))
        {
            GetViewport().SetInputAsHandled();
            Apply(PauseInput.Pause);
        }
        else if (_menu.State == PauseState.Paused && @event.IsActionPressed(CancelAction))
        {
            GetViewport().SetInputAsHandled();
            Apply(PauseInput.Cancel);
        }
    }

    /// <summary>Resumes the game. Connect the Resume button's <c>pressed</c> here.</summary>
    public void Resume() => Apply(PauseInput.Resume);

    /// <summary>Shows the options screen. Connect the Options button's <c>pressed</c> here.</summary>
    public void OpenOptions() => Apply(PauseInput.OpenOptions);

    /// <summary>Goes back to the start menu. Connect the Exit button's <c>pressed</c> here.</summary>
    public void ExitToStartMenu() => Apply(PauseInput.Exit);

    /// <summary>The options screen closed. Connect its <c>Closed</c> here; it may be deferred.</summary>
    public void OnOptionsClosed() => Apply(PauseInput.OptionsClosed);

    public override void _ExitTree()
    {
        if (!_pausedTree)
            return;
        _pausedTree = false;
        GetTree().Paused = false;
    }

    private void Apply(PauseInput input)
    {
        var from = _menu.State;
        _menu = _menu.Apply(input);
        var to = _menu.State;
        if (from == to)
            return;

        switch (from, to)
        {
            case (PauseState.Running, PauseState.Paused):
                _focusBeforePause = GetViewport().GuiGetFocusOwner();
                SetTreePaused(true);
                Publish(new GamePausedEvent());
                EmitSignal(SignalName.MenuVisibilityChanged, true);
                EmitSignal(SignalName.MenuOpened);
                break;
            case (PauseState.Paused, PauseState.Running):
                EmitSignal(SignalName.MenuVisibilityChanged, false);
                Resumed();
                break;
            case (PauseState.Paused, PauseState.Options):
                EmitSignal(SignalName.MenuVisibilityChanged, false);
                EmitSignal(SignalName.OptionsOpened);
                break;
            case (PauseState.Options, PauseState.Paused):
                EmitSignal(SignalName.MenuVisibilityChanged, true);
                EmitSignal(SignalName.ReturnedFromOptions);
                break;
            case (PauseState.Options, PauseState.Running):
                EmitSignal(SignalName.OptionsClosing);
                Resumed();
                break;
            case (PauseState.Paused, PauseState.Exiting):
                Publish(new SceneChangeRequestedEvent(StartMenuScene));
                break;
        }
    }

    private void Resumed()
    {
        SetTreePaused(false);
        Publish(new GameResumedEvent());
        if (_focusBeforePause is { } focus && IsInstanceValid(focus) && focus.IsVisibleInTree())
            focus.GrabFocus();
        _focusBeforePause = null;
    }

    private void SetTreePaused(bool paused)
    {
        _pausedTree = paused;
        GetTree().Paused = paused;
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
