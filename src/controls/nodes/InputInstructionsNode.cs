#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Controls.Events;
using InteractiveFiction.Controls.Models;

namespace InteractiveFiction.Controls.Nodes;

/// <summary>
/// Shows the input instructions for the scheme the player uses: one instruction for the keyboard and mouse, one for a
/// controller. Each is a scene of its own with a <c>Control</c> root, which a designer lays out; this node only tells
/// each one whether to show, with <see cref="KeyboardMouseVisibilityChangedEventHandler"/> and
/// <see cref="ControllerVisibilityChangedEventHandler"/>.
/// </summary>
/// <remarks>
/// <para>
/// Both instructions start hidden. Once the bus is set up it asks the input scheme detector for the latest scheme
/// (<see cref="InputSchemeRequestedEvent"/>), and shows the matching instruction on every
/// <see cref="InputSchemeChangedEvent"/>. On <see cref="InputScheme.Unknown"/> it does nothing, since the player has not
/// given any input yet; the first input brings a real scheme.
/// </para>
/// <para>
/// <c>scenes/driving_input_instructions.tscn</c> is this node with the driving instructions in the top-left corner,
/// wired up. Connect each signal to its instruction's <c>set_visible</c>; the connections may be deferred.
/// </para>
/// <para>
/// A screen that can be played mirrored, such as a drive to screen left, tells it with <see cref="OnMirroredChanged"/>;
/// it passes that on to every instruction with <see cref="MirroredChangedEventHandler"/>, whether it shows or not, so
/// each shows its mirror image, such as left for right.
/// </para>
/// </remarks>
public partial class InputInstructionsNode : CanvasLayer, IDomainEventConsumer, IDomainEventPublisher
{
    private InputScheme _shown = InputScheme.Unknown;

    /// <summary>Whether the keyboard and mouse instruction shows. Connect it to that instruction's <c>set_visible</c>.</summary>
    [Signal] public delegate void KeyboardMouseVisibilityChangedEventHandler(bool visible);

    /// <summary>Whether the controller instruction shows. Connect it to that instruction's <c>set_visible</c>.</summary>
    [Signal] public delegate void ControllerVisibilityChangedEventHandler(bool visible);

    /// <summary>
    /// Whether the screen is mirrored, passed on from <see cref="OnMirroredChanged"/>. Connect it to every instruction's
    /// <c>OnMirroredChanged</c> (<see cref="InputInstructionNode"/>).
    /// </summary>
    [Signal] public delegate void MirroredChangedEventHandler(bool mirrored);

    public event Action<DomainEventDto>? EmitDomainEvent;

    public void OnBusSetup() =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new InputSchemeRequestedEvent() });

    /// <summary>Whether the screen is mirrored left to right, such as on a drive to screen left.</summary>
    public void OnMirroredChanged(bool mirrored) => EmitSignal(SignalName.MirroredChanged, mirrored);

    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is InputSchemeChangedEvent changed)
            Show(changed.Scheme);
    }

    private void Show(InputScheme scheme)
    {
        if (scheme == InputScheme.Unknown || scheme == _shown)
            return;

        _shown = scheme;
        EmitSignal(SignalName.KeyboardMouseVisibilityChanged, scheme == InputScheme.KeyboardMouse);
        EmitSignal(SignalName.ControllerVisibilityChanged, scheme == InputScheme.Controller);
    }
}
