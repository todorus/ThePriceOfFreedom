#nullable enable

using System.Collections.Immutable;
using Godot;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Dto;

/// <summary>How a car placed by hand is painted: a colour of the traffic's palette, or its own when the index is −1.</summary>
public readonly record struct ShotCarPaint(int PaletteIndex, Color Color);

/// <summary>
/// A staged shot, from the shot scene's root to its parts: the road, the bike's ride up to the hero point and the turn at
/// every step of it, and how the traffic is filled in. Immutable, so it is safe to keep across deferred signals.
/// </summary>
public partial class ShotStageDto : RefCounted
{
    /// <summary>Counts the stagings: a later one replaces an earlier one.</summary>
    public int Generation { get; init; }

    /// <summary>The road.</summary>
    public ShotDrive? Drive { get; init; }

    /// <summary>The bike's steps, one a physics tick, oldest first; the last is the hero point.</summary>
    public ImmutableList<RidePose> Ride { get; init; } = [];

    /// <summary>How far the rider turns the bike at every step, −1 (right) to 1 (left), as the game's bike reports it.</summary>
    public ImmutableList<float> Turns { get; init; } = [];

    /// <summary>How fast the bike rides, in metres per second.</summary>
    public float Speed { get; init; }

    /// <summary>How many steps a second the ride is played in.</summary>
    public int TicksPerSecond { get; init; } = 60;

    /// <summary>How long the bike holds still at the hero point before the shot is ready, in seconds.</summary>
    public float HoldTime { get; init; }

    /// <summary>How the traffic is filled in.</summary>
    public ShotTrafficSettings Traffic { get; init; } = new();

    /// <summary>The seed the game's traffic is filled in with, and its car types picked with.</summary>
    public int TrafficSeed { get; init; }

    /// <summary>How each car placed by hand is painted, in the order of <see cref="ShotTrafficSettings.Cars"/>.</summary>
    public ImmutableList<ShotCarPaint> CarPaints { get; init; } = [];

    /// <summary>The bike at the hero point, on the ground plane, and which way it faces.</summary>
    public RidePose? Hero => Ride.IsEmpty ? null : Ride[^1];
}
