using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How <see cref="TrafficPattern"/> fills the highway's lanes with cars. Lengths are in metres, speeds in metres per
/// second. Every car in a lane drives at that lane's speed, so a lane keeps its formation and never runs into itself;
/// a car that changes lane takes on the new lane's speed.
/// </summary>
public sealed record TrafficSettings
{
    /// <summary>Picks one formation out of every formation these settings can give.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>
    /// The speed of every lane, from the slow lane to the fast lane. The slow lane is on the right-hand side of the
    /// direction of travel, as on a road where traffic keeps right. A lane beyond the list drives at the last speed.
    /// </summary>
    public ImmutableArray<float> LaneSpeeds { get; init; } = [20f, 25f, 30f, 35f];

    /// <summary>The length of road each possible car has to itself, in its lane.</summary>
    public float SlotLength { get; init; } = 30f;

    /// <summary>How likely a slot holds a car, from 0 (empty road) to 1 (every slot taken).</summary>
    public float Density { get; init; } = 0.4f;

    /// <summary>How long a car is.</summary>
    public float CarLength { get; init; } = 4.6f;

    /// <summary>How wide a car is.</summary>
    public float CarWidth { get; init; } = 1.9f;

    /// <summary>How tall a car is.</summary>
    public float CarHeight { get; init; } = 1.5f;

    /// <summary>The least space between two cars in the same lane, bumper to bumper.</summary>
    public float MinGap { get; init; } = 6f;

    /// <summary>How far ahead of the bike cars exist. Keep it beyond the edge of the screen, so none pop in.</summary>
    public float SpawnAhead { get; init; } = 250f;

    /// <summary>How far behind the bike cars exist. Keep it beyond the edge of the screen, so none pop in.</summary>
    public float SpawnBehind { get; init; } = 120f;

    /// <summary>How far around the bike's starting point the road starts out empty, in every lane.</summary>
    public float StartClearance { get; init; } = 30f;

    /// <summary>
    /// How likely a car is to try to change into a lane beside it, once every second. It only does when that lane has
    /// room for it; the bike does not count.
    /// </summary>
    public float LaneChangeChance { get; init; } = 0.05f;

    /// <summary>How long a car takes to move over into the lane beside it, in seconds. Keep it well above the bike's.</summary>
    public float LaneChangeTime { get; init; } = 3f;

    /// <summary>
    /// How close to the line between two lanes the bike counts as riding it. Neither lane's cars reach within
    /// (lane width − car width) / 2 of the line; keep this a little under that, for the bike's own width.
    /// </summary>
    public float LineMargin { get; init; } = 0.6f;

    /// <summary>The least time the bike rides a line before the traffic sets a trap for it, in seconds.</summary>
    public float TrapDelayMin { get; init; } = 3f;

    /// <summary>The most time the bike rides a line before the traffic sets a trap for it, in seconds.</summary>
    public float TrapDelayMax { get; init; } = 5f;

    /// <summary>How far a car may stray from the middle of its slot, without coming closer than <see cref="MinGap"/>.</summary>
    public float MaxJitter => MathF.Max(0, (SlotLength - CarLength - MinGap) / 2);

    /// <summary>The speed of <paramref name="lane"/>, out of <paramref name="laneCount"/>, for a journey in <paramref name="direction"/>.</summary>
    public float SpeedOf(int lane, int laneCount, TravelDirection direction)
    {
        if (LaneSpeeds.IsDefaultOrEmpty)
            return 0;
        var clamped = Math.Clamp(lane, 0, Math.Max(laneCount - 1, 0));
        // Lane 0 is screen down, which is the right-hand side when travelling right, and the left-hand side when travelling left.
        var rank = direction == TravelDirection.Right ? clamped : laneCount - 1 - clamped;
        return LaneSpeeds[Math.Clamp(rank, 0, LaneSpeeds.Length - 1)];
    }

    /// <summary>These settings with every value in a range the pattern can work with.</summary>
    public TrafficSettings Sanitized()
    {
        var carLength = MathF.Max(CarLength, 0.1f);
        var minGap = MathF.Max(MinGap, 0);
        return this with
        {
            LaneSpeeds = LaneSpeeds.IsDefault ? [] : LaneSpeeds.Select(speed => MathF.Max(speed, 0)).ToImmutableArray(),
            CarLength = carLength,
            CarWidth = MathF.Max(CarWidth, 0.1f),
            CarHeight = MathF.Max(CarHeight, 0.1f),
            MinGap = minGap,
            SlotLength = MathF.Max(SlotLength, carLength + minGap),
            Density = Math.Clamp(Density, 0, 1),
            SpawnAhead = MathF.Max(SpawnAhead, 0),
            SpawnBehind = MathF.Max(SpawnBehind, 0),
            StartClearance = MathF.Max(StartClearance, 0),
            LaneChangeChance = Math.Clamp(LaneChangeChance, 0, 1),
            LaneChangeTime = MathF.Max(LaneChangeTime, 0.1f),
            LineMargin = MathF.Max(LineMargin, 0),
            TrapDelayMin = MathF.Max(TrapDelayMin, 0),
            TrapDelayMax = MathF.Max(TrapDelayMax, MathF.Max(TrapDelayMin, 0)),
        };
    }
}
