using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>Where the driving camera hangs, in metres, and how it frames the bike.</summary>
public sealed record CameraSettings
{
    /// <summary>How high above the road the camera hangs.</summary>
    public float Height { get; init; } = 40f;

    /// <summary>How far to the side of the road, towards screen down, the camera hangs.</summary>
    public float Back { get; init; } = 32f;

    /// <summary>The camera's vertical field of view, in degrees.</summary>
    public float FieldOfView { get; init; } = 40f;

    /// <summary>
    /// How far the bike stays from the screen edge behind it, as a fraction of the screen's width, so the player sees
    /// far ahead and a little behind.
    /// </summary>
    public float EdgeMargin { get; init; } = 0.25f;

    /// <summary>How quickly the camera follows the road up and down the screen, per second; higher is tighter.</summary>
    public float Smoothing { get; init; } = 4f;

    /// <summary>
    /// How far past a split's nose, in metres, the camera eases from between both branches onto the one the bike took.
    /// Until the nose it keeps between them, whichever lanes the bike is in, so a late change of branch never has to
    /// swing it back.
    /// </summary>
    public float ForkRelease { get; init; } = 40f;

    /// <summary>The distance from the camera to what it looks at.</summary>
    public float Distance => MathF.Sqrt(Height * Height + Back * Back);

    /// <summary>These settings with every value in a range the camera can work with.</summary>
    public CameraSettings Sanitized() => this with
    {
        Height = MathF.Max(Height, 0.1f),
        Back = MathF.Max(Back, 0),
        FieldOfView = Math.Clamp(FieldOfView, 1, 170),
        EdgeMargin = Math.Clamp(EdgeMargin, 0, 0.5f),
        Smoothing = MathF.Max(Smoothing, 0),
        ForkRelease = MathF.Max(ForkRelease, 0),
    };
}

/// <summary>
/// Frames the bike from high to the side of the road. The camera never turns: it looks straight across the road,
/// down at the point it focuses on, so the road runs across the screen. The focus leads the bike in the direction of
/// travel, so the bike sits <see cref="CameraSettings.EdgeMargin"/> from the screen edge behind it.
/// </summary>
public static class CameraFraming
{
    /// <summary>How wide the view is at <paramref name="distance"/> from the camera.</summary>
    /// <param name="distance">How far from the camera.</param>
    /// <param name="fieldOfView">The vertical field of view, in degrees.</param>
    /// <param name="aspect">The screen's width over its height.</param>
    public static float VisibleWidth(float distance, float fieldOfView, float aspect) =>
        2 * distance * MathF.Tan(fieldOfView * MathF.PI / 360) * aspect;

    /// <summary>
    /// How far, along X, the focus is ahead of the bike: half the visible width less the margin, towards the
    /// direction of travel.
    /// </summary>
    public static float Lead(CameraSettings settings, float aspect, TravelDirection direction)
    {
        var s = settings.Sanitized();
        return direction.Sign() * (0.5f - s.EdgeMargin) * VisibleWidth(s.Distance, s.FieldOfView, aspect);
    }

    /// <summary>
    /// The point on the ground the camera looks at, as (X, Z): leading the bike along X, level with the road at
    /// <paramref name="roadZ"/>.
    /// </summary>
    public static Vector2 Focus(float bikeX, float roadZ, CameraSettings settings, float aspect, TravelDirection direction) =>
        new(bikeX + Lead(settings, aspect, direction), roadZ);

    /// <summary>
    /// Where along Z the camera wants to follow the road to, with the bike at <paramref name="distance"/> along the
    /// spine and the focus <paramref name="lead"/> ahead of it: halfway between the road at the bike and the road
    /// <paramref name="lead"/> further along, so both stay in view through the bends.
    /// </summary>
    public static float RoadTarget(HighwaySpine spine, float distance, float lead, TravelDirection direction) =>
        (spine.PositionAt(distance).Y + spine.PositionAt(distance + lead * direction.Sign()).Y) / 2;

    /// <summary>
    /// <see cref="RoadTarget(HighwaySpine, float, float, TravelDirection)"/> on a road that may split: halfway between
    /// the road at the bike, at <paramref name="bike"/>, and the road <paramref name="lead"/> further along. Where the
    /// road splits within that, it takes the middle of both branches. On a branch, it stays between both branches until
    /// the bike is past the nose, where the walls keep it on its branch for good, whichever lanes it rides before then.
    /// From the nose it eases onto the bike's branch over <paramref name="release"/> metres, without a step, so the camera
    /// never commits to a branch the bike can still leave.
    /// </summary>
    public static float RoadTarget(RouteNetwork network, RoutePoint bike, float lead, float release)
    {
        if (!network.Sections.ContainsKey(bike.Section))
            return 0;
        var own = Along(network, bike, lead);
        if (network.ForkOf(bike.Section) is not { } fork || fork.SideOf(bike.Section) is not { } side)
            return own;
        var other = fork.Branch(side.Other()).Section;
        if (!network.Sections.ContainsKey(other))
            return own;

        var past = bike.T - fork.Branch(side).Nose;
        var share = past <= 0 ? 0 : release <= 0 ? 1 : Taper.Smooth(past / release);
        if (share >= 1)
            return own;
        var theirs = Along(network, network.At(other, bike.T, 0), lead);
        var weight = 0.5f + share / 2;
        return weight * own + (1 - weight) * theirs;
    }

    /// <summary>Halfway between the road at <paramref name="bike"/> and every road <paramref name="lead"/> further along.</summary>
    private static float Along(RouteNetwork network, RoutePoint bike, float lead)
    {
        var here = network.Sections[bike.Section].Frame.PointAt(bike.T, 0).Y;
        var ahead = network.Ahead(bike, MathF.Abs(lead));
        return ahead.Count == 0 ? here : (here + ahead.Average(point => point.Y)) / 2;
    }

    /// <summary>Where the camera hangs to look at <paramref name="focus"/>, on the ground at (X, Z).</summary>
    public static Vector3 Position(Vector2 focus, CameraSettings settings)
    {
        var s = settings.Sanitized();
        return new Vector3(focus.X, s.Height, focus.Y + s.Back);
    }

    /// <summary>
    /// <paramref name="current"/> moved towards <paramref name="target"/> over <paramref name="delta"/> seconds, at
    /// <paramref name="smoothing"/> per second, the same whatever the frame rate.
    /// </summary>
    public static float Follow(float current, float target, float smoothing, float delta) =>
        current + (target - current) * (1 - MathF.Exp(-MathF.Max(smoothing, 0) * MathF.Max(delta, 0)));
}
