#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Options.Events;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// Hands the game's text options to a dialog view. It asks the options' owner for them once the bus is set up, and
/// raises <see cref="TextSpeedChangedEventHandler"/> with every <see cref="GameOptionsChangedEvent"/>, so the dialog
/// follows a change the player makes while it is shown.
/// </summary>
/// <remarks>
/// A bus participant, so the bus wires it. Connect <see cref="TextSpeedChangedEventHandler"/> to the column's
/// <c>SetTextSpeed</c>; the connection may be deferred.
/// </remarks>
public partial class DialogOptionsNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>
    /// How fast a paragraph is revealed as the player reads, and while they fast-forward, in pixels per second.
    /// </summary>
    [Signal] public delegate void TextSpeedChangedEventHandler(float reveal, float fastForward);

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new GameOptionsRequestedEvent() });

    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is GameOptionsChangedEvent { Options.Text: { } text })
            EmitSignal(SignalName.TextSpeedChanged, text.RevealSpeed, text.FastForwardSpeed);
    }
}
