#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Dialog.Events;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// The debug skip in the dialog: in a debug build, <c>debug_skip</c> (Tab, the controller's Back) raises
/// <see cref="SkipRequestedEventHandler"/> while the dialog is in use, and the column shows everything at once and picks
/// the first of every choice until the story offers options on the map or ends. In a release build it does nothing.
/// </summary>
/// <remarks>
/// It reads the action before the GUI does, and marks it handled while the dialog is in use, so Tab does not also move
/// the focus. It publishes <see cref="DialogSkipRequestedEvent"/> for telemetry, so it is a bus participant. Connect
/// <c>Presenter.ActiveChanged</c> to <see cref="SetActive"/> and <see cref="SkipRequestedEventHandler"/> to the column's
/// <c>SkipToMap</c>; both may be deferred.
/// </remarks>
public partial class DialogSkipNode : Node, IDomainEventPublisher
{
    /// <summary>Skip to the next options on the map, or the end.</summary>
    [Signal] public delegate void SkipRequestedEventHandler();

    private static readonly StringName DebugSkip = "debug_skip";

    private bool _active;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>Whether the dialog is in use. Connect <c>Presenter.ActiveChanged</c> here.</summary>
    public void SetActive(bool active) => _active = active;

    public override void _Input(InputEvent @event)
    {
        if (!_active || !OS.IsDebugBuild() || @event.IsEcho() || !@event.IsActionPressed(DebugSkip))
            return;

        GetViewport().SetInputAsHandled();
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new DialogSkipRequestedEvent() });
        EmitSignal(SignalName.SkipRequested);
    }
}
