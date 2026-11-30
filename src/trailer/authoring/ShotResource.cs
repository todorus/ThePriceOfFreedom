#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Driving.Authoring;
using InteractiveFiction.Driving.Models;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Authoring;

/// <summary>
/// One staged shot: the road and how it bends, the bike's ride up to the hero point where it is frozen, how the rider
/// turns (which the bike's lean follows), and the traffic around it. Save one per shot and swap it on the shot scene's
/// root to restage. Lengths are in metres.
/// </summary>
[Tool]
[GlobalClass]
public partial class ShotResource : Resource
{
    private const int CurveSamples = 256;

    private static readonly ShotRoadSettings RoadDefaults = new();
    private static readonly ShotRideSettings RideDefaults = new();
    private static readonly ShotLeanSettings LeanDefaults = new();
    private static readonly ShotTrafficSettings TrafficDefaults = new();

    private int _seed = 1;
    private DrivingResource? _driving;
    private TravelDirection _direction = RoadDefaults.Direction;
    private float _behind = RoadDefaults.Behind;
    private float _ahead = RoadDefaults.Ahead;
    private Curve? _bend = Flat(-60, 60);
    private int _lane = RideDefaults.Lane;
    private float _speedKmh = 300f;
    private float _routeLength = RideDefaults.Length;
    private Curve? _weave = Flat(-8, 8);
    private int _ticksPerSecond = 240;
    private ShotLeanMode _leanMode = LeanDefaults.Mode;
    private float _turn = LeanDefaults.Turn;
    private float _turnScale = LeanDefaults.Scale;
    private float _holdTime = 1f;
    private bool _fill = TrafficDefaults.Fill;
    private int _trafficSeed = -1;
    private float _trafficTime = (float)TrafficDefaults.Time;
    private float _fillBehind = TrafficDefaults.Behind;
    private float _fillAhead = TrafficDefaults.Ahead;
    private float _clearance = TrafficDefaults.Clearance;
    private Godot.Collections.Array<ShotCarResource> _cars = [];

    /// <summary>
    /// The drive's seed, as a drive in the game has one: the skyline, the gantries and the game's traffic each take
    /// their own seed from it. Change it for another city around the same road.
    /// </summary>
    [ExportCategory("Road")]
    [Export(PropertyHint.Range, "0,100000,1,or_greater")]
    public int Seed { get => _seed; set => Set(ref _seed, value); }

    /// <summary>The game's driving settings the road is laid out with: its lanes, shoulders and walls.</summary>
    [Export]
    public DrivingResource? Driving { get => _driving; set => SetResource(ref _driving, value); }

    /// <summary>Which way the bike and all traffic ride. The hero point always faces along it.</summary>
    [Export]
    public TravelDirection Direction { get => _direction; set => Set(ref _direction, value); }

    /// <summary>How far the road runs before the hero point.</summary>
    [Export(PropertyHint.Range, "20,2000,1,or_greater,suffix:m")]
    public float Behind { get => _behind; set => Set(ref _behind, value); }

    /// <summary>How far the road runs on past the hero point.</summary>
    [Export(PropertyHint.Range, "20,2000,1,or_greater,suffix:m")]
    public float Ahead { get => _ahead; set => Set(ref _ahead, value); }

    /// <summary>
    /// Where the road heads, in degrees, from where it starts (0) to where it ends (1); the hero point is at
    /// Behind / (Behind + Ahead). Higher turns the road to the rider's left. Only changes count: a flat curve is a
    /// straight road, a ramp a steady bend. None is a straight road.
    /// </summary>
    [Export]
    public Curve? Bend { get => _bend; set => SetResource(ref _bend, value); }

    /// <summary>The lane the bike rides in, before its weave: 0 is the lane nearest screen down in the game.</summary>
    [ExportCategory("Ride")]
    [Export(PropertyHint.Range, "0,8,1,or_greater")]
    public int Lane { get => _lane; set => Set(ref _lane, value); }

    /// <summary>How fast the bike rides; with the trail's lifetime, it sets how long the light trail is.</summary>
    [Export(PropertyHint.Range, "20,360,1,or_greater,suffix:km/h")]
    public float SpeedKmh { get => _speedKmh; set => Set(ref _speedKmh, value); }

    /// <summary>How far before the hero point the ride starts. Only the last speed × trail lifetime of it glows.</summary>
    [Export(PropertyHint.Range, "0,400,0.5,or_greater,suffix:m")]
    public float RouteLength { get => _routeLength; set => Set(ref _routeLength, value); }

    /// <summary>
    /// How far, in metres, the ride is off its lane's middle, from where it starts (0) to the hero point (1); positive is
    /// to the rider's left. A flat curve keeps to the lane. None keeps to the lane.
    /// </summary>
    [Export]
    public Curve? Weave { get => _weave; set => SetResource(ref _weave, value); }

    /// <summary>
    /// How many steps a second the ride is played in, as the physics tick rate while it plays. More steps lay a smoother
    /// trail; the game rides at 60.
    /// </summary>
    [Export(PropertyHint.Range, "30,960,1")]
    public int TicksPerSecond { get => _ticksPerSecond; set => Set(ref _ticksPerSecond, value); }

    /// <summary>
    /// Where the rider's turn comes from, which the bike's lean follows: from the ride, as in the game; fixed; or upright.
    /// How far a turn leans the bike is tuned on the bike's Lean node in the shot scene.
    /// </summary>
    [ExportCategory("Lean")]
    [Export]
    public ShotLeanMode LeanMode { get => _leanMode; set => Set(ref _leanMode, value); }

    /// <summary>
    /// With a fixed lean mode, the turn held at the hero point: from −1 (fully to the rider's right) to 1 (fully to
    /// their left). At or above the lean's full speed, a turn of 1 leans the bike by its maximum lean angle.
    /// </summary>
    [Export(PropertyHint.Range, "-1,1,0.01")]
    public float Turn { get => _turn; set => Set(ref _turn, value); }

    /// <summary>With the ride's own lean mode, how much more the rider turns than the ride does: 1 as in the game.</summary>
    [Export(PropertyHint.Range, "0,4,0.05,or_greater")]
    public float TurnScale { get => _turnScale; set => Set(ref _turnScale, value); }

    /// <summary>How long the bike holds still at the hero point before the shot is ready, so its lean settles.</summary>
    [Export(PropertyHint.Range, "0,5,0.05,or_greater,suffix:s")]
    public float HoldTime { get => _holdTime; set => Set(ref _holdTime, value); }

    /// <summary>Whether the lanes are filled with the game's own traffic, around the hero point.</summary>
    [ExportCategory("Traffic")]
    [Export]
    public bool Fill { get => _fill; set => Set(ref _fill, value); }

    /// <summary>
    /// Picks another formation of the game's traffic, and other car types in it, without changing the scenery; −1 takes
    /// it from the drive's <see cref="Seed"/>, as the game does.
    /// </summary>
    [Export(PropertyHint.Range, "-1,10000,1,or_greater")]
    public int TrafficSeed { get => _trafficSeed; set => Set(ref _trafficSeed, value); }

    /// <summary>How far into the drive the traffic is taken: scrub it to slide the formation along the lanes.</summary>
    [Export(PropertyHint.Range, "0,600,0.05,or_greater,suffix:s")]
    public float TrafficTime { get => _trafficTime; set => Set(ref _trafficTime, value); }

    /// <summary>How far behind the hero point the game's traffic is filled in.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float FillBehind { get => _fillBehind; set => Set(ref _fillBehind, value); }

    /// <summary>How far ahead of the hero point the game's traffic is filled in.</summary>
    [Export(PropertyHint.Range, "0,1000,1,or_greater,suffix:m")]
    public float FillAhead { get => _fillAhead; set => Set(ref _fillAhead, value); }

    /// <summary>How close a car of the game's traffic may come to the bike's ride before it is left out.</summary>
    [Export(PropertyHint.Range, "0,10,0.05,or_greater,suffix:m")]
    public float Clearance { get => _clearance; set => Set(ref _clearance, value); }

    /// <summary>Cars placed by hand, relative to the hero point; never left out.</summary>
    [Export]
    public Godot.Collections.Array<ShotCarResource> Cars
    {
        get => _cars;
        set
        {
            // Arrays emit unconditionally: the Inspector may write back the same instance it was handed.
            _cars = value ?? [];
            EmitChanged();
        }
    }

    /// <summary>The nested resources whose own changes restage the shot: watch every one of them.</summary>
    public IEnumerable<Resource> Nested() =>
        new Resource?[] { Driving, Bend, Weave }.Concat(Cars).OfType<Resource>();

    /// <summary>The game's driving settings the road is laid out with.</summary>
    public DrivingSettings ToDrivingSettings() => Driving?.ToDrivingSettings() ?? DrivingSettings.Default;

    /// <summary>The road.</summary>
    public ShotRoadSettings ToRoadSettings() => new()
    {
        Behind = Behind,
        Ahead = Ahead,
        Direction = Direction,
        Bend = Sampled(Bend),
    };

    /// <summary>The ride.</summary>
    public ShotRideSettings ToRideSettings() => new()
    {
        Lane = Lane,
        Speed = SpeedKmh / 3.6f,
        Length = RouteLength,
        Weave = Sampled(Weave),
    };

    /// <summary>How the rider turns.</summary>
    public ShotLeanSettings ToLeanSettings() => new() { Mode = LeanMode, Turn = Turn, Scale = TurnScale };

    /// <summary>The traffic.</summary>
    public ShotTrafficSettings ToTrafficSettings() => new()
    {
        Fill = Fill,
        Time = TrafficTime,
        Behind = FillBehind,
        Ahead = FillAhead,
        Clearance = Clearance,
        Cars = Cars.Where(car => car is not null).Select(car => car.ToCarSpec()).ToImmutableList(),
    };

    /// <summary>
    /// <paramref name="curve"/> as a plain function of 0 to 1, sampled once, so nothing holds the curve once the shot is
    /// staged.
    /// </summary>
    private static Func<float, float>? Sampled(Curve? curve)
    {
        if (curve is null || curve.PointCount == 0)
            return null;
        var samples = new float[CurveSamples + 1];
        for (var i = 0; i <= CurveSamples; i++)
            samples[i] = curve.Sample(curve.MinDomain + (curve.MaxDomain - curve.MinDomain) * i / CurveSamples);
        return u =>
        {
            var at = Math.Clamp(u, 0, 1) * CurveSamples;
            var low = Math.Min((int)at, CurveSamples - 1);
            return samples[low] + (samples[low + 1] - samples[low]) * (at - low);
        };
    }

    /// <summary>A flat curve at 0 from 0 to 1, with room to move between <paramref name="min"/> and <paramref name="max"/>.</summary>
    private static Curve Flat(float min, float max)
    {
        var curve = new Curve { MinValue = min, MaxValue = max };
        curve.AddPoint(new Vector2(0, 0));
        curve.AddPoint(new Vector2(1, 0));
        return curve;
    }

    private void Set<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        EmitChanged();
    }

    private void SetResource<T>(ref T? field, T? value)
        where T : Resource
    {
        if (ReferenceEquals(field, value))
            return;
        field = value;
        EmitChanged();
    }
}
