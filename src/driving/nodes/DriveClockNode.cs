#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Driving.Dto;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// The drive's clock, and the countdown to its time limit. It keeps the drive's <see cref="Race"/> and its
/// <see cref="Countdown"/>: the physics step moves it on, which makes the clock the authority on how long the drive took,
/// and on whether it failed or completed, and every frame shows the time
/// left between two steps (<see cref="Countdown.Shown"/>), in milliseconds, so the countdown runs smoothly. It hands
/// each part of the time to its own label (<see cref="MinutesChangedEventHandler"/>,
/// <see cref="SecondsChangedEventHandler"/> and <see cref="MillisecondsChangedEventHandler"/>), whenever that part
/// changes, so the separators between them keep their places while the digits change; and the whole of it to
/// <see cref="TextChangedEventHandler"/>. It shows only on a drive with a time limit.
/// </summary>
/// <remarks>
/// <para>
/// The race is a one-way state machine (<see cref="RaceState"/>). Once the time runs out, the drive has failed: the clock
/// stops at <c>0:00.000</c>, publishes <see cref="DriveTimeExpiredEvent"/> and raises <see cref="FailedEventHandler"/>,
/// once. Once the bike arrives in time, on any drive with or without a limit, the drive is completed: the clock stops,
/// publishes <see cref="DriveFinishedEvent"/> and raises <see cref="CompletedEventHandler"/>, once. Whichever comes first
/// decides it, so a bike that crosses the finish after the time ran out finishes nothing.
/// </para>
/// <para>
/// <c>scenes/drive_clock.tscn</c> is this node with its labels at the top centre, wired up. Connect the driving root's
/// <c>Prepared</c> to <see cref="OnPrepared"/>, its <c>RouteChanged</c> to <see cref="OnRouteChanged"/> and the bike's
/// <c>Moved</c> to <see cref="OnBikeMoved"/>, and <see cref="CompletedEventHandler"/> and <see cref="FailedEventHandler"/>
/// to the arrival's and the drive result's <c>OnCompleted</c> and <c>OnFailed</c>; every connection may be deferred, as
/// each signal carries the drive's <see cref="Drive.Generation"/>. It publishes through the bus, which finds it when the
/// scene is registered.
/// </para>
/// </remarks>
[GlobalClass]
public partial class DriveClockNode : CanvasLayer, IDomainEventPublisher
{
    private Drive? _drive;
    private Race? _race;
    private double _step;
    private float _path;
    private CountdownParts? _parts;

    /// <summary>The time left, whole, such as <c>16:39.873</c>.</summary>
    [Signal] public delegate void TextChangedEventHandler(string text);

    /// <summary>The minutes left, such as <c>16</c>. Connect it to the minutes label's <c>set_text</c>.</summary>
    [Signal] public delegate void MinutesChangedEventHandler(string minutes);

    /// <summary>The seconds left within the minute, such as <c>39</c>. Connect it to the seconds label's <c>set_text</c>.</summary>
    [Signal] public delegate void SecondsChangedEventHandler(string seconds);

    /// <summary>The milliseconds left within the second, such as <c>873</c>. Connect it to the milliseconds label's <c>set_text</c>.</summary>
    [Signal] public delegate void MillisecondsChangedEventHandler(string milliseconds);

    /// <summary>
    /// The bike arrived in time: the drive of <paramref name="generation"/> is completed. Connect it to the arrival's and
    /// the drive result's <c>OnCompleted</c>.
    /// </summary>
    [Signal] public delegate void CompletedEventHandler(int generation);

    /// <summary>
    /// The time ran out: the drive of <paramref name="generation"/> has failed. Connect it to the arrival's and the drive
    /// result's <c>OnFailed</c>.
    /// </summary>
    [Signal] public delegate void FailedEventHandler(int generation);

    /// <summary>Where the race is; <see cref="RaceState.Driving"/> before a drive is prepared.</summary>
    public RaceState State => _race?.State ?? RaceState.Driving;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>The drive to time. Connect the driving root's <c>Prepared</c> here.</summary>
    public void OnPrepared(DriveDto dto)
    {
        if (dto.Value is not { } drive)
            return;

        _drive = drive;
        _race = new Race(new Countdown(drive.TimeLimit));
        _step = 0;
        _path = 0;
        _parts = null;
        Visible = drive.TimeLimit is not null;
        Show(_race.Clock.Remaining);
    }

    /// <summary>
    /// The drive, changed: a detour taken pushes the target back. Connect the driving root's <c>RouteChanged</c> here;
    /// it may be deferred, and a version older than the one timed is ignored.
    /// </summary>
    public void OnRouteChanged(DriveDto dto)
    {
        if (dto.Value is { } drive && drive.Updates(_drive))
            _drive = drive;
    }

    /// <summary>
    /// Where the bike is, and how far it has ridden along the road; the drive is completed once it has arrived, unless it
    /// failed first. Connect the bike's <c>Moved</c> here.
    /// </summary>
    public void OnBikeMoved(Vector3 position, float distance)
    {
        _path = distance;
        if (_race is not { Driving: true } race || _drive is not { } drive || !drive.Arrived(distance))
            return;

        _race = race.Arrive();
        var clock = _race.Clock;
        Show(clock.Remaining);
        Publish(new DriveFinishedEvent(clock.Elapsed, clock.Limit, clock.DeadlineMet));
        EmitSignal(SignalName.Completed, drive.Generation);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_race is not { Driving: true } race || _drive is not { } drive)
            return;

        _step = delta;
        _race = race.Tick(delta);
        if (_race.State != RaceState.Failed || _race.Clock.Limit is not { } limit)
            return;

        Show(_race.Clock.Remaining);
        Publish(new DriveTimeExpiredEvent(limit, _path));
        EmitSignal(SignalName.Failed, drive.Generation);
    }

    public override void _Process(double delta)
    {
        if (_race is { } race)
            Show(race.Clock.Shown(Engine.GetPhysicsInterpolationFraction(), _step));
    }

    private void Show(TimeSpan? remaining)
    {
        if (remaining is not { } left)
            return;
        var parts = CountdownReadout.Parts(left);
        if (parts == _parts)
            return;
        if (parts.Minutes != _parts?.Minutes)
            EmitSignal(SignalName.MinutesChanged, parts.Minutes);
        if (parts.Seconds != _parts?.Seconds)
            EmitSignal(SignalName.SecondsChanged, parts.Seconds);
        if (parts.Milliseconds != _parts?.Milliseconds)
            EmitSignal(SignalName.MillisecondsChanged, parts.Milliseconds);
        _parts = parts;
        EmitSignal(SignalName.TextChanged, parts.Text);
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
