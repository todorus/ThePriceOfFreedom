using System.Collections.Immutable;
using System.Numerics;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Trailer.Models;

/// <summary>
/// The road of a shot: how far it runs either side of the hero point and how it bends. Lengths are in metres, the
/// heading in degrees.
/// </summary>
public sealed record ShotRoadSettings
{
    /// <summary>How far the road runs before the hero point, the way the journey goes.</summary>
    public float Behind { get; init; } = 300f;

    /// <summary>How far the road runs on past the hero point.</summary>
    public float Ahead { get; init; } = 500f;

    /// <summary>The distance between two samples of the road's centre line.</summary>
    public float Spacing { get; init; } = 2f;

    /// <summary>Which way the journey, and all traffic, runs.</summary>
    public TravelDirection Direction { get; init; } = TravelDirection.Right;

    /// <summary>
    /// Where the road heads, in degrees, at <c>u</c> from 0 (where the journey enters the road) to 1 (where it leaves
    /// it). Only the change matters: the road always heads straight along its course at the hero point. A higher heading
    /// turns the road to the rider's left. None for a straight road.
    /// </summary>
    public Func<float, float>? Bend { get; init; }

    /// <summary>These settings with every length long enough to build a road from.</summary>
    public ShotRoadSettings Sanitized() => this with
    {
        Behind = MathF.Max(Behind, 1),
        Ahead = MathF.Max(Ahead, 1),
        Spacing = Math.Clamp(Spacing, 0.25f, 20),
    };

    /// <summary>Where along the road, from 0 to 1, the hero point is.</summary>
    public float HeroAt
    {
        get
        {
            var s = Sanitized();
            return s.Behind / (s.Behind + s.Ahead);
        }
    }
}

/// <summary>
/// The drive a shot is staged on: a road that never splits, built around the shot's own centre line, and where along
/// it the hero point is (<see cref="HeroT"/>, in the journey's own distance).
/// </summary>
public sealed record ShotDrive(Drive Drive, float HeroT)
{
    /// <summary>The road, the way the journey drives it.</summary>
    public RoadFrame Frame => Drive.Network.First.Frame;

    /// <summary>The road's only section.</summary>
    public RoadSection Section => Drive.Network.First;
}

/// <summary>
/// Builds the road of a shot. The road is laid out around the hero point, where the bike is frozen, which is always at
/// the origin with the road heading along the journey's course there (+X travelling right, −X travelling left). Cameras
/// placed around the origin stay on the action however the road bends.
/// </summary>
public static class ShotRoad
{
    /// <summary>
    /// The centre line of the road <paramref name="settings"/> describe, the way the journey drives it, through the
    /// origin. It is integrated from the hero point outwards, from the heading <see cref="ShotRoadSettings.Bend"/> gives.
    /// </summary>
    public static RoadFrame Frame(ShotRoadSettings settings)
    {
        var s = settings.Sanitized();
        var total = s.Behind + s.Ahead;
        var course = RouteGenerator.Course(s.Direction);
        var hero = Degrees(s, s.HeroAt);
        // A heading turned to the rider's left is a lower angle on (X, Z), whichever way the journey runs.
        float Heading(float along) => course - (Degrees(s, (along + s.Behind) / total) - hero) * MathF.PI / 180f;

        var step = s.Spacing / 2;
        var ahead = Walk(s.Ahead, step, along => Heading(along), 1);
        var behind = Walk(s.Behind, step, along => Heading(-along), -1);
        var points = new List<Vector2>(behind.Count + ahead.Count);
        for (var i = behind.Count - 1; i >= 1; i--)
            points.Add(behind[i]);
        points.AddRange(ahead);
        return RoadFrame.Through(points, s.Direction, s.Spacing);
    }

    /// <summary>
    /// A drive on the road of <paramref name="settings"/>, set up as <paramref name="driving"/> says (its lanes, its
    /// bike and its traffic speeds), but along the shot's own road: a straight drive with no splits, as long as the
    /// road, with the shot's centre line put in place of the generated one. The bike starts right at the road's start.
    /// </summary>
    public static ShotDrive Drive(DrivingSettings driving, ShotRoadSettings settings)
    {
        var frame = Frame(settings);
        var direction = settings.Direction;
        var straight = driving with
        {
            Bike = driving.Bike with { StartDistance = 0 },
            Arrival = driving.Arrival with { RunOut = 0 },
        };
        var drive = Driving.Models.Drive.Generate(straight, direction, RoutePlan.Straight(frame.Length));
        var network = drive.Network;
        var generated = network.First.Frame.Length;
        var sections = network.Sections.ToImmutableSortedDictionary(
            pair => pair.Key,
            pair => pair.Value with { Frame = frame });
        var pieces = network.Pieces
            .Select(piece => piece with
            {
                Frame = frame,
                From = MathF.Min(piece.From, frame.Length),
                To = piece.To >= generated - 1e-3f ? frame.Length : MathF.Min(piece.To, frame.Length),
            })
            .ToImmutableList();
        var shot = drive with { Network = network with { Sections = sections, Pieces = pieces } };
        var heroT = frame.Project(Vector2.Zero).Distance;
        return new ShotDrive(shot, heroT);
    }

    private static float Degrees(ShotRoadSettings settings, float u)
    {
        var value = settings.Bend?.Invoke(Math.Clamp(u, 0, 1)) ?? 0;
        return float.IsFinite(value) ? value : 0;
    }

    /// <summary>The points every <paramref name="step"/> from the origin, <paramref name="length"/> one way.</summary>
    private static List<Vector2> Walk(float length, float step, Func<float, float> heading, int sign)
    {
        var points = new List<Vector2> { Vector2.Zero };
        var position = Vector2.Zero;
        var along = 0f;
        while (along < length - 1e-4f)
        {
            var next = MathF.Min(along + step, length);
            var h = heading((along + next) / 2);
            position += new Vector2(MathF.Cos(h), MathF.Sin(h)) * ((next - along) * sign);
            points.Add(position);
            along = next;
        }

        return points;
    }
}
