using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Trailer.Models;

/// <summary>A car in a shot: where it stands on the ground plane, which way it faces, and how it is painted.</summary>
/// <param name="Position">On the ground plane (X, Z).</param>
/// <param name="Forward">Its unit direction on the ground plane.</param>
/// <param name="PaletteKey">
/// For a car of the game's traffic, what picks its colour from the palette, as the game picks it: the key modulo the
/// palette's length. None for a car placed by hand.
/// </param>
/// <param name="Manual">For a car placed by hand, which one it is, in the order they were given. None otherwise.</param>
public sealed record ShotCar(Vector2 Position, Vector2 Forward, ulong? PaletteKey, int? Manual)
{
    /// <summary>
    /// Which of the traffic's car types it is: for a car of the game's traffic, the one the game picks for it
    /// (<see cref="TrafficCarMix.Pick"/>); for a car placed by hand, the one asked for.
    /// </summary>
    public int Type { get; init; }
}

/// <summary>A car placed by hand, relative to the hero point. Lengths in metres, the yaw in degrees.</summary>
/// <param name="Lane">Its lane, 0 nearest screen down, as in the game.</param>
/// <param name="Along">How far ahead of the hero point it stands, along the road; behind it when negative.</param>
/// <param name="Nudge">How far off its lane's middle it stands, positive to the rider's left.</param>
/// <param name="Yaw">How far it turns off the road's direction, positive to the rider's left, as in a lane change.</param>
/// <param name="Type">Which of the traffic's car types it is.</param>
public readonly record struct ShotCarSpec(int Lane, float Along, float Nudge, float Yaw, int Type = 0);

/// <summary>The traffic of a shot: the game's own traffic around the hero point, and cars placed by hand.</summary>
public sealed record ShotTrafficSettings
{
    /// <summary>Whether the lanes are filled with the game's own traffic.</summary>
    public bool Fill { get; init; } = true;

    /// <summary>How far, in seconds, into the drive the game's traffic is taken: another moment, another formation.</summary>
    public double Time { get; init; } = 30;

    /// <summary>How far behind the hero point the game's traffic is filled in.</summary>
    public float Behind { get; init; } = 120f;

    /// <summary>How far ahead of the hero point the game's traffic is filled in.</summary>
    public float Ahead { get; init; } = 250f;

    /// <summary>How close, in metres, a car of the game's traffic may come to the bike's ride before it is left out.</summary>
    public float Clearance { get; init; } = 2f;

    /// <summary>The cars placed by hand; never left out.</summary>
    public ImmutableList<ShotCarSpec> Cars { get; init; } = [];

    /// <summary>These settings with every distance never negative.</summary>
    public ShotTrafficSettings Sanitized() => this with
    {
        Time = double.IsFinite(Time) ? Math.Max(Time, 0) : 0,
        Behind = MathF.Max(Behind, 0),
        Ahead = MathF.Max(Ahead, 0),
        Clearance = MathF.Max(Clearance, 0),
    };
}

/// <summary>Places the cars of a shot.</summary>
public static class ShotTraffic
{
    /// <summary>
    /// The cars of <paramref name="settings"/> on <paramref name="drive"/>: the game's traffic around the hero point,
    /// without the ones that come within the clearance of <paramref name="ride"/>, then the cars placed by hand.
    /// </summary>
    /// <param name="traffic">How the game fills its lanes (its seed, its spacing, its speeds).</param>
    /// <param name="carSize">The room a car takes: its width (X) and length (Y), of the largest car type.</param>
    /// <param name="mix">How the game picks each car's type; none for one type.</param>
    public static ImmutableList<ShotCar> Place(
        ShotDrive drive,
        TrafficSettings traffic,
        ShotTrafficSettings settings,
        IReadOnlyList<RidePose> ride,
        Vector2 carSize,
        TrafficCarMix? mix = null)
    {
        var s = settings.Sanitized();
        var formation = s.Fill ? Clear(Formation(drive, traffic, s, mix), ride, s.Clearance, carSize) : [];
        return formation.AddRange(Placed(drive, s.Cars));
    }

    /// <summary>
    /// The game's traffic within the settings' reach of the hero point, at the settings' moment, each car of the type the
    /// game picks for it from <paramref name="mix"/> and the traffic's seed.
    /// </summary>
    public static ImmutableList<ShotCar> Formation(
        ShotDrive drive, TrafficSettings traffic, ShotTrafficSettings settings, TrafficCarMix? mix = null)
    {
        var s = settings.Sanitized();
        var road = TrafficRoad.On(traffic with { SpawnBehind = s.Behind, SpawnAhead = s.Ahead }, drive.Drive);
        var hero = drive.Section.PathStart + drive.HeroT;
        var laneChange = road.Settings.Sanitized().LaneChangeTime;
        var cars = ImmutableList.CreateBuilder<ShotCar>();
        foreach (var car in TrafficPattern.Around(road, hero, s.Time))
        {
            if (road.Place(car, laneChange) is not var (point, _)
                || !drive.Drive.Network.Sections.TryGetValue(point.Section, out var section))
                continue;
            var frame = section.Frame;
            cars.Add(new ShotCar(frame.PointAt(point.T, point.Offset), frame.Forward(point.T), PaletteKey(car.Id), null)
            {
                Type = mix?.Pick(car.Id, traffic.Seed) ?? 0,
            });
        }

        return cars.ToImmutable();
    }

    /// <summary>
    /// <paramref name="cars"/> without the cars of the game's traffic whose footprint comes within
    /// <paramref name="clearance"/> of any step of <paramref name="ride"/>. Cars placed by hand always stay.
    /// </summary>
    public static ImmutableList<ShotCar> Clear(
        IReadOnlyList<ShotCar> cars, IReadOnlyList<RidePose> ride, float clearance, Vector2 carSize) =>
        cars.Where(car => car.Manual is not null || !ride.Any(pose => Distance(car, pose.Position, carSize) < clearance))
            .ToImmutableList();

    /// <summary>The cars placed by hand, on <paramref name="drive"/>, relative to its hero point.</summary>
    public static ImmutableList<ShotCar> Placed(ShotDrive drive, IReadOnlyList<ShotCarSpec> cars)
    {
        var frame = drive.Frame;
        var section = drive.Section;
        var layout = drive.Drive.Layout;
        var sign = frame.Direction.Sign();
        return cars.Select((spec, index) =>
        {
            var t = Math.Clamp(drive.HeroT + spec.Along, 0, frame.Length);
            var lane = Math.Clamp(spec.Lane, 0, section.Lanes - 1);
            var offset = section.LaneOffset(layout, lane) + spec.Nudge * sign;
            var yaw = spec.Yaw * MathF.PI / 180f;
            var left = frame.Normal(t) * sign;
            var forward = frame.Forward(t) * MathF.Cos(yaw) + left * MathF.Sin(yaw);
            return new ShotCar(frame.PointAt(t, offset), Vector2.Normalize(forward), null, index) { Type = Math.Max(spec.Type, 0) };
        }).ToImmutableList();
    }

    /// <summary>What picks a traffic car's colour from the palette, as the game's car spawner does.</summary>
    public static ulong PaletteKey(TrafficCarId id) => (ulong)(id.Slot * 7919 + id.Lane * 104729);

    /// <summary>How far <paramref name="point"/> is from the footprint of <paramref name="car"/>: 0 inside it.</summary>
    public static float Distance(ShotCar car, Vector2 point, Vector2 carSize)
    {
        var forward = car.Forward.LengthSquared() > 1e-10f ? Vector2.Normalize(car.Forward) : Vector2.UnitX;
        var side = new Vector2(-forward.Y, forward.X);
        var local = point - car.Position;
        var along = MathF.Max(MathF.Abs(Vector2.Dot(local, forward)) - carSize.Y / 2, 0);
        var across = MathF.Max(MathF.Abs(Vector2.Dot(local, side)) - carSize.X / 2, 0);
        return MathF.Sqrt(along * along + across * across);
    }
}
