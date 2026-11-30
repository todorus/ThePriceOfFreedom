using System.Collections.Immutable;
using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>How the lanes to take before a split are shown, in metres and seconds.</summary>
public sealed record GuidanceSettings
{
    /// <summary>How far before a split the chevrons on its correct lanes start.</summary>
    public float Lead { get; init; } = 400f;

    /// <summary>How far past the nose of the correct branch the chevrons run on, so they lead the bike into it.</summary>
    public float Follow { get; init; } = 40f;

    /// <summary>How far apart two chevrons in a lane are.</summary>
    public float Spacing { get; init; } = 12f;

    /// <summary>How long a chevron is, from its tails to its tip.</summary>
    public float Length { get; init; } = 3f;

    /// <summary>How wide a chevron is, across the road, as a share of the lane.</summary>
    public float Width { get; init; } = 0.6f;

    /// <summary>How thick a chevron's arms are, along the road.</summary>
    public float Stroke { get; init; } = 0.9f;

    /// <summary>How long one pulse takes.</summary>
    public float Period { get; init; } = 0.8f;

    /// <summary>
    /// How far apart two crests of the pulse are along the road, as it runs towards the split; 0 makes every chevron
    /// pulse together.
    /// </summary>
    public float WaveLength { get; init; } = 48f;

    /// <summary>The widest screen, width over height, that must not see the chevrons vanish behind the bike.</summary>
    public float WidestScreen { get; init; } = 2.4f;

    /// <summary>These settings with every value in a range the guidance can work with.</summary>
    public GuidanceSettings Sanitized() => this with
    {
        Lead = MathF.Max(Lead, 1),
        Follow = MathF.Max(Follow, 0),
        Spacing = MathF.Max(Spacing, 0.5f),
        Length = MathF.Max(Length, 0.05f),
        Width = Math.Clamp(Width, 0.05f, 1),
        Stroke = MathF.Max(Stroke, 0.01f),
        Period = MathF.Max(Period, 0.05f),
        WaveLength = MathF.Max(WaveLength, 0),
        WidestScreen = Math.Clamp(WidestScreen, 0.5f, 8),
    };
}

/// <summary>
/// A stretch of road whose lanes show the way: from <paramref name="From"/> to <paramref name="To"/> into
/// <paramref name="Frame"/>, the <paramref name="Lanes"/> lanes between <paramref name="Low"/> and
/// <paramref name="High"/>. <paramref name="PathStart"/> is the path distance of the frame's start.
/// </summary>
public sealed record GuideStrip(
    int Section, RoadFrame Frame, float From, float To, Taper Low, Taper High, int Lanes, float PathStart);

/// <summary>
/// How far, in metres across the road, a vertex of a chevron's arm is from the arm's outline: its
/// <paramref name="Tail"/> end, its <paramref name="Front"/> edge (from the tail to the tip) and its
/// <paramref name="Back"/> edge. Where the two arms meet is no outline. Each distance runs evenly across the arm, so the
/// shader can tell how far any point of it is from the outline.
/// </summary>
public readonly record struct ChevronEdges(float Tail, float Front, float Back);

/// <summary>
/// The chevrons' mesh, and for every vertex the path distance of the chevron it belongs to, which sets where in the
/// pulse it is, and how far it is from the chevron's outline.
/// </summary>
public sealed record GuideMesh(MeshData Mesh, ImmutableArray<float> Along, ImmutableArray<ChevronEdges> Edges);

/// <summary>
/// Shows the way at a split, in time: a row of chevrons on every lane of the correct branch, pointing the way to go,
/// from <see cref="GuidanceSettings.Lead"/> before the split, round with the correct branch where the branches part, and
/// a little way into it. A pulse runs along the rows towards the split. The chevrons stay until the bike has left them
/// behind the camera.
/// </summary>
public static class LaneGuide
{
    /// <summary>How far above the road the chevrons lie: above the road, below its lines.</summary>
    public const float Lift = HighwayGeometry.LineLift / 2;

    /// <summary>How far, besides a chevron's length, the camera may show past where the chevrons end.</summary>
    private const float Slack = 10f;

    /// <summary>The stretches of road whose lanes show the way at <paramref name="fork"/>.</summary>
    public static ImmutableList<GuideStrip> For(RouteNetwork network, Fork fork, GuidanceSettings settings)
    {
        var s = settings.Sanitized();
        var layout = network.Layout;
        var half = layout.LaneCount / 2;
        var width = half * layout.LaneWidth;
        var strips = ImmutableList.CreateBuilder<GuideStrip>();

        // Before the split: the far half of the lanes for the far branch, the near half for the near one.
        if (network.Sections.TryGetValue(fork.Parent, out var parent))
        {
            var (low, high) = fork.Correct == ForkSide.Far ? (0f, width) : (-width, 0f);
            strips.Add(new GuideStrip(parent.Id, parent.Frame, MathF.Max(parent.Length - s.Lead, 0), parent.Length,
                Taper.Constant(low), Taper.Constant(high), half, parent.PathStart));
        }

        // Where the branches part, the lanes follow the correct branch round; past its nose, on into it.
        var centre = fork.Centre(fork.Correct, layout);
        strips.Add(new GuideStrip(fork.Parent, fork.Zone, 0, fork.ZoneNose, centre - width / 2, centre + width / 2, half, fork.Path));
        var correct = fork.Branch(fork.Correct);
        if (network.Sections.TryGetValue(correct.Section, out var branch))
            strips.Add(new GuideStrip(branch.Id, branch.Frame, correct.Nose, MathF.Min(correct.Nose + s.Follow, branch.Length),
                Taper.Constant(-width / 2), Taper.Constant(width / 2), half, branch.PathStart));

        return strips.ToImmutable();
    }

    /// <summary>
    /// The chevrons at <paramref name="fork"/>: one every <see cref="GuidanceSettings.Spacing"/> of path distance in
    /// every correct lane, pointing the way the journey runs, just above the road.
    /// </summary>
    public static GuideMesh Chevrons(RouteNetwork network, Fork fork, GuidanceSettings settings)
    {
        var s = settings.Sanitized();
        var layout = network.Layout;
        var buffer = new MeshBuffer();
        var along = ImmutableArray.CreateBuilder<float>();
        var edges = ImmutableArray.CreateBuilder<ChevronEdges>();
        var half = s.Length / 2;
        var arm = s.Width * layout.LaneWidth / 2;

        foreach (var strip in For(network, fork, s))
        {
            // Every chevron stands at a whole number of spacings of path distance, so the rows run on evenly from one
            // stretch to the next. A chevron belongs to the stretch its middle is on.
            var first = MathF.Ceiling((strip.PathStart + strip.From) / s.Spacing) * s.Spacing;
            for (var path = first; path < strip.PathStart + strip.To; path += s.Spacing)
            {
                var t = path - strip.PathStart;
                for (var lane = 0; lane < strip.Lanes; lane++)
                {
                    float Centre(float at) => strip.Low.At(at) + (lane + 0.5f) * layout.LaneWidth;
                    var tip = Point(strip.Frame, t + half, Centre(t + half));
                    var tipBack = Point(strip.Frame, t + half - s.Stroke, Centre(t + half - s.Stroke));
                    foreach (var side in new[] { -1, 1 })
                    {
                        var tail = Point(strip.Frame, t - half, Centre(t - half) + side * arm);
                        var tailBack = Point(strip.Frame, t - half - s.Stroke, Centre(t - half - s.Stroke) + side * arm);
                        buffer.Quad(Lifted(tailBack), Lifted(tipBack), Lifted(tip), Lifted(tail), Vector3.UnitY);
                        for (var corner = 0; corner < 4; corner++)
                            along.Add(path);

                        // The same corners: each lies on two of the arm's edges and some way from the third.
                        edges.Add(new ChevronEdges(0, Distance(tailBack, tail, tip), 0));
                        edges.Add(new ChevronEdges(Distance(tipBack, tail, tailBack), Distance(tipBack, tail, tip), 0));
                        edges.Add(new ChevronEdges(Distance(tip, tail, tailBack), 0, Distance(tip, tailBack, tipBack)));
                        edges.Add(new ChevronEdges(0, 0, Distance(tail, tailBack, tipBack)));
                    }
                }
            }
        }

        return new GuideMesh(buffer.ToMeshData(), along.ToImmutable(), edges.ToImmutable());
    }

    /// <summary>
    /// The point <paramref name="t"/> into <paramref name="frame"/> and <paramref name="offset"/> to its side, carried on
    /// straight past either end of it, so a chevron at the start of a stretch keeps its tails.
    /// </summary>
    private static Vector2 Point(RoadFrame frame, float t, float offset)
    {
        var at = Math.Clamp(t, 0, frame.Length);
        return frame.PointAt(at, offset) + frame.Forward(at) * (t - at);
    }

    /// <summary>How far <paramref name="point"/> is from the line through <paramref name="a"/> and <paramref name="b"/>.</summary>
    private static float Distance(Vector2 point, Vector2 a, Vector2 b)
    {
        var line = b - a;
        var length = line.Length();
        if (length < 1e-6f)
            return Vector2.Distance(point, a);
        var offset = point - a;
        return MathF.Abs(line.X * offset.Y - line.Y * offset.X) / length;
    }

    /// <summary>
    /// Where in the pulse, from 0 (the low colour) to 1 (the high colour), the chevron at path distance
    /// <paramref name="along"/> is, <paramref name="time"/> seconds in. The crests run along the rows towards the split,
    /// <see cref="GuidanceSettings.WaveLength"/> apart, and pass every chevron once a
    /// <see cref="GuidanceSettings.Period"/>; with no wave length, every chevron pulses together.
    /// </summary>
    /// <remarks><c>lane_guide.gdshader</c> works it out the same way on the GPU.</remarks>
    public static float Pulse(double time, float along, GuidanceSettings settings)
    {
        var s = settings.Sanitized();
        var wave = s.WaveLength > 0 ? along / s.WaveLength : 0;
        return 0.5f + 0.5f * MathF.Sin((float)(2 * Math.PI * (time / s.Period - wave)));
    }

    /// <summary>The path distance where the chevrons at <paramref name="fork"/> end, a little past its nose.</summary>
    public static float End(RouteNetwork network, Fork fork, GuidanceSettings settings) =>
        For(network, fork, settings) is [.., var last] ? last.PathStart + last.To : fork.Path;

    /// <summary>The path distance where the chevrons at <paramref name="fork"/> start.</summary>
    public static float Start(Fork fork, GuidanceSettings settings) => fork.Path - settings.Sanitized().Lead;

    /// <summary>
    /// Whether the chevrons ending at <paramref name="end"/> have gone off camera behind the bike at
    /// <paramref name="bike"/>: it is further past them than the camera shows behind it, on the widest screen.
    /// </summary>
    public static bool OutOfSight(float end, float bike, CameraSettings camera, GuidanceSettings settings)
    {
        var s = settings.Sanitized();
        var c = camera.Sanitized();
        var behind = c.EdgeMargin * CameraFraming.VisibleWidth(c.Distance, c.FieldOfView, s.WidestScreen);
        return bike - end > behind + s.Length + Slack;
    }

    private static Vector3 Lifted(Vector2 point) => new(point.X, Lift, point.Y);
}
