#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Controls.Events;
using InteractiveFiction.Controls.Models;

namespace InteractiveFiction.Controls.Nodes;

/// <summary>
/// Tells which input scheme the player uses: the keyboard and mouse, or a controller. It is the
/// <c>InputSchemeDetector</c> autoload, so it sees every input from the start menu on, and the event bus finds it there.
/// </summary>
/// <remarks>
/// <para>
/// Every input event is classified: keys, mouse buttons, mouse motion and trackpad gestures are the keyboard and mouse;
/// controller buttons, and sticks and triggers pushed at least <see cref="InputSchemeTracker.AxisThreshold"/>, are the
/// controller. Anything else, such as touch or an action fired by code, is ignored. When the scheme differs from the
/// last one, it publishes an <see cref="InputSchemeChangedEvent"/>; the same scheme again publishes nothing.
/// </para>
/// <para>
/// It answers every <see cref="InputSchemeRequestedEvent"/> with an <see cref="InputSchemeChangedEvent"/> carrying the
/// scheme it recorded last, which is <see cref="InputScheme.Unknown"/> before any input. It never marks input handled.
/// It sits after <c>FocusNavigation</c> in the autoloads, so it gets every event before that node marks the menu
/// navigation handled.
/// </para>
/// </remarks>
public partial class InputSchemeDetectorNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    private InputSchemeTracker _tracker = new();

    public event Action<DomainEventDto>? EmitDomainEvent;

    public override void _Ready() => ProcessMode = ProcessModeEnum.Always;

    public override void _Input(InputEvent @event)
    {
        var (next, changed) = _tracker.Observe(SchemeOf(@event));
        _tracker = next;
        if (changed)
            Publish(new InputSchemeChangedEvent(next.Latest));
    }

    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is InputSchemeRequestedEvent)
            Publish(new InputSchemeChangedEvent(_tracker.Latest));
    }

    private static InputScheme SchemeOf(InputEvent @event) => @event switch
    {
        InputEventKey or InputEventMouseButton or InputEventMouseMotion or InputEventGesture => InputScheme.KeyboardMouse,
        InputEventJoypadButton => InputScheme.Controller,
        InputEventJoypadMotion motion when InputSchemeTracker.IsDeliberateAxis(motion.AxisValue) => InputScheme.Controller,
        _ => InputScheme.Unknown,
    };

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
