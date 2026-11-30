#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The debug skip in a drive: in a debug build, <c>debug_skip</c> (Tab, the controller's Back) tells the clock and the
/// arrival that the bike is at the target, once per drive, so the drive ends as an arrival does. In a release build it
/// does nothing.
/// </summary>
/// <remarks>
/// <para>
/// It raises <see cref="ArrivedEventHandler"/> with the bike's last position and the drive's target, as the bike's own
/// <c>Moved</c> would on arriving. The clock then stops and publishes <c>DriveFinishedEvent</c> with the time actually
/// taken, so the deadline is met if time was left. The arrival fades out and goes back to where the drive came from.
/// A mission's outcome and the player's move to its destination follow as after any drive. Once the bike has arrived on
/// its own, the drive was skipped, or the time ran out (<see cref="DriveTimeExpiredEvent"/>: the drive has failed, and
/// can no longer finish), it does nothing more. It publishes <see cref="DriveSkippedEvent"/> just before, for telemetry.
/// </para>
/// <para>
/// Connect the driving root's <c>Prepared</c> to <see cref="OnPrepared"/> and <c>RouteChanged</c> to
/// <see cref="OnRouteChanged"/>, the bike's <c>Moved</c> to <see cref="OnBikeMoved"/>, and
/// <see cref="ArrivedEventHandler"/> to the clock's and the arrival's <c>OnBikeMoved</c>. Every connection may be
/// deferred.
/// </para>
/// </remarks>
public partial class DriveSkipNode : Node, IDomainEventPublisher, IDomainEventConsumer
{
    /// <summary>The bike is taken to be at the target: where it is, and the target as a path distance.</summary>
    [Signal] public delegate void ArrivedEventHandler(Vector3 position, float distance);

    private static readonly StringName DebugSkip = "debug_skip";

    private Drive? _drive;
    private Vector3 _position;
    private float _path;
    private bool _done;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>A drive whose time ran out has failed, and is no longer skipped to its finish.</summary>
    public void OnDomainEvent(DomainEventDto dto)
    {
        if (dto.Value is DriveTimeExpiredEvent)
            _done = true;
    }

    /// <summary>The drive to skip. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;

        _drive = drive;
        _path = 0;
        _done = false;
    }

    /// <summary>The drive, changed: a detour taken pushes the target back. Connect the driving root's <c>RouteChanged</c> here.</summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is { } drive && drive.Updates(_drive))
            _drive = drive;
    }

    /// <summary>Where the bike is, and how far it has ridden along the road. Connect the bike's <c>Moved</c> here.</summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        _position = position;
        _path = distance;
        if (_drive is { } drive && drive.Arrived(distance))
            _done = true;
    }

    public override void _Input(InputEvent @event)
    {
        if (!OS.IsDebugBuild() || @event.IsEcho() || !@event.IsActionPressed(DebugSkip))
            return;
        if (_done || _drive is not { } drive)
            return;

        GetViewport().SetInputAsHandled();
        _done = true;
        var target = drive.Progress.Target;
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new DriveSkippedEvent(_path, target) });
        EmitSignal(SignalName.Arrived, _position, target);
    }
}
