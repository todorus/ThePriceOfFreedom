using System.Collections.Immutable;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// One car, told apart from every other by the track it came from (on a plain highway, its lane) and its slot in that
/// track's formation.
/// </summary>
public readonly record struct TrafficCarId(int Lane, long Slot);

/// <summary>
/// A car on the highway, at <paramref name="Distance"/> along the spine, driving at <paramref name="Speed"/> in the
/// direction of travel. A car keeps to <paramref name="Lane"/>, unless it is changing into it from
/// <see cref="FromLane"/>: then it is <see cref="Progress"/> of the way across, and its speed is blending from the old
/// lane's into the new lane's.
/// </summary>
/// <param name="Id">The car's place in the formation it came from; its lane there need not be the lane it is in now.</param>
/// <param name="Lane">The lane the car is in, or changing into.</param>
/// <param name="Distance">How far along the spine the car's middle is.</param>
/// <param name="Speed">How fast the car goes, in metres per second.</param>
public sealed record TrafficCar(TrafficCarId Id, int Lane, double Distance, float Speed)
{
    /// <summary>The lane the car is leaving; <see cref="Lane"/> when it is not changing lane.</summary>
    public int FromLane { get; init; } = Lane;

    /// <summary>How far through its lane change the car is, from 0 to 1; 1 when it is not changing lane.</summary>
    public float Progress { get; init; } = 1;

    /// <summary>Whether the car is on its way from one lane to another.</summary>
    public bool IsChanging => Progress < 1 && FromLane != Lane;

    /// <summary>Whether the car takes up room in <paramref name="lane"/>: its own, and while changing the one it leaves.</summary>
    public bool Occupies(int lane) => lane == Lane || (IsChanging && lane == FromLane);

    /// <summary>How far to the side of the spine the car's middle is; positive is screen up.</summary>
    public float Offset(HighwayLayout layout)
    {
        var from = layout.LaneOffset(FromLane);
        return from + (layout.LaneOffset(Lane) - from) * Ease(Progress);
    }

    /// <summary>How fast the car moves sideways, towards screen up, when a lane change takes <paramref name="laneChangeTime"/>.</summary>
    public float LateralSpeed(HighwayLayout layout, float laneChangeTime)
    {
        if (!IsChanging || laneChangeTime <= 0)
            return 0;
        var p = Math.Clamp(Progress, 0, 1);
        return (layout.LaneOffset(Lane) - layout.LaneOffset(FromLane)) * 6 * p * (1 - p) / laneChangeTime;
    }

    /// <summary>Smoothstep: starts and ends the sideways move gently.</summary>
    private static float Ease(float t)
    {
        var p = Math.Clamp(t, 0, 1);
        return p * p * (3 - 2 * p);
    }
}

/// <summary>
/// Where the cars are, at any moment, around the bike. Each lane is a fixed formation moving at the lane's speed in
/// the direction of travel: its road is cut into slots of <see cref="TrafficSettings.SlotLength"/>, and each slot holds
/// a car or not, a little off its middle, both decided by hashing the seed, the lane and the slot. Nothing is stored,
/// so the same moment always gives the same cars, and a car that leaves the window around the bike and comes back is
/// the same car in the same place.
/// </summary>
public static class TrafficPattern
{
    private const ulong PhaseSalt = 1;
    private const ulong OccupiedSalt = 2;
    private const ulong JitterSalt = 3;

    /// <summary>
    /// The cars within <see cref="TrafficSettings.SpawnBehind"/> behind and <see cref="TrafficSettings.SpawnAhead"/>
    /// ahead of the bike, <paramref name="time"/> seconds into a journey that started at <paramref name="startDistance"/>,
    /// ordered by lane and then by slot. These are the cars of the formations, each in its own lane; once a car is on
    /// the road, <see cref="TrafficFlow"/> drives it and may move it to another lane.
    /// </summary>
    /// <param name="settings">How the lanes are filled.</param>
    /// <param name="laneCount">How many lanes the highway has.</param>
    /// <param name="spineLength">How long the highway is; cars only drive on it.</param>
    /// <param name="direction">Which way the journey, and so all traffic, runs.</param>
    /// <param name="startDistance">Where along the spine the journey started.</param>
    /// <param name="bikeDistance">Where along the spine the bike is now.</param>
    /// <param name="time">How long ago the journey started, in seconds.</param>
    public static ImmutableList<TrafficCar> Around(
        TrafficSettings settings,
        int laneCount,
        float spineLength,
        TravelDirection direction,
        float startDistance,
        float bikeDistance,
        double time) =>
        Around(new TrafficRoad(settings, new HighwayLayout { LaneCount = laneCount }, spineLength, direction, startDistance),
            bikeDistance, time);

    /// <summary>
    /// The cars of every track of <paramref name="road"/> within <see cref="TrafficSettings.SpawnBehind"/> behind and
    /// <see cref="TrafficSettings.SpawnAhead"/> ahead of the bike at <paramref name="bikeDistance"/>,
    /// <paramref name="time"/> seconds into the journey, ordered by track and then by slot. Each track is a formation at
    /// its own speed, its slots counted from where the journey started, and a car is only where its track runs.
    /// </summary>
    public static ImmutableList<TrafficCar> Around(TrafficRoad road, float bikeDistance, double time)
    {
        var s = road.Settings.Sanitized();
        var sign = road.Sign;
        var jitter = s.MaxJitter;

        // Along: how far from the start in the direction of travel.
        double bike = sign * (bikeDistance - road.StartDistance);
        double from = bike - s.SpawnBehind, to = bike + s.SpawnAhead;

        var cars = ImmutableList.CreateBuilder<TrafficCar>();
        foreach (var track in road.TrackIds)
        {
            var speed = road.SpeedOf(track);
            var shift = speed * time;
            var phase = Unit(s.Seed, track, 0, PhaseSalt) * s.SlotLength;
            var first = (long)Math.Floor((from - shift - phase - jitter) / s.SlotLength);
            var last = (long)Math.Ceiling((to - shift - phase + jitter) / s.SlotLength);
            for (var slot = first; slot <= last; slot++)
            {
                if (Unit(s.Seed, track, slot, OccupiedSalt) >= s.Density)
                    continue;
                var home = phase + slot * s.SlotLength + (2 * Unit(s.Seed, track, slot, JitterSalt) - 1) * jitter;
                if (Math.Abs(home) < s.StartClearance)
                    continue;
                var along = home + shift;
                if (along < from || along > to)
                    continue;
                var distance = road.StartDistance + sign * along;
                if (!road.Holds(track, distance))
                    continue;
                cars.Add(new TrafficCar(new TrafficCarId(track, slot), track, distance, speed));
            }
        }

        return cars.ToImmutable();
    }

    /// <summary>A number in [0, 1) that depends only on its arguments (SplitMix64).</summary>
    internal static double Unit(int seed, int lane, long slot, ulong salt)
    {
        var x = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL
                          ^ (ulong)lane * 0xC2B2AE3D27D4EB4FUL
                          ^ (ulong)slot * 0x165667B19E3779F9UL
                          ^ salt * 0xD6E8FEB86659FD93UL);
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        x ^= x >> 31;
        return (x >> 11) * (1.0 / (1UL << 53));
    }
}
