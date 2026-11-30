using System.Numerics;

namespace InteractiveFiction.Driving.Models;

/// <summary>
/// How the player's bike handles. Speeds are in metres per second, accelerations in metres per second squared, angles
/// in radians.
/// </summary>
public sealed record BikeSettings
{
    /// <summary>The fastest the bike goes: 98 m/s, about 353 km/h.</summary>
    public float MaxSpeed { get; init; } = 98f;

    /// <summary>How fast the bike is going when the journey starts.</summary>
    public float StartSpeed { get; init; } = 28f;

    /// <summary>How quickly the bike speeds up at full throttle.</summary>
    public float Acceleration { get; init; } = 14f;

    /// <summary>How quickly the bike slows down at full brake.</summary>
    public float Braking { get; init; } = 30f;

    /// <summary>How quickly the bike slows down with neither throttle nor brake.</summary>
    public float Drag { get; init; } = 1.5f;

    /// <summary>How far the bike turns away from the road's direction when steering fully up or down.</summary>
    public float MaxSteerAngle { get; init; } = 0.3f;

    /// <summary>How quickly the bike turns, towards the steer or back in line with the road.</summary>
    public float SteerRate { get; init; } = 2.5f;

    /// <summary>The lane the bike starts in.</summary>
    public int StartLane { get; init; } = 1;

    /// <summary>How far in from the end of the highway it travels away from the bike starts.</summary>
    public float StartDistance { get; init; } = 30f;

    /// <summary>These settings with every value in a range the bike can handle.</summary>
    public BikeSettings Sanitized()
    {
        var maxSpeed = MathF.Max(MaxSpeed, 0);
        return this with
        {
            MaxSpeed = maxSpeed,
            StartSpeed = Math.Clamp(StartSpeed, 0, maxSpeed),
            Acceleration = MathF.Max(Acceleration, 0),
            Braking = MathF.Max(Braking, 0),
            Drag = MathF.Max(Drag, 0),
            MaxSteerAngle = Math.Clamp(MaxSteerAngle, 0, MathF.PI / 2),
            SteerRate = MathF.Max(SteerRate, 0),
            StartLane = Math.Max(StartLane, 0),
            StartDistance = MathF.Max(StartDistance, 0),
        };
    }
}

/// <summary>What the player asks of the bike, each from −1 to 1.</summary>
/// <param name="Horizontal">Screen right is positive: towards the direction of travel accelerates, away from it brakes.</param>
/// <param name="Vertical">Screen up is positive: steers towards the far side of the road.</param>
/// <param name="Pedals">
/// The controller's triggers, whatever the direction of travel: positive accelerates (the right trigger), negative
/// brakes (the left trigger). It adds to <paramref name="Horizontal"/>.
/// </param>
public readonly record struct BikeInput(float Horizontal, float Vertical, float Pedals = 0);

/// <summary>The bike's speed, and how far it is turned away from the road's direction.</summary>
/// <param name="Speed">How fast it goes, along its heading; never negative.</param>
/// <param name="Steer">The angle between its heading and the direction of travel along the spine. Positive turns it screen up.</param>
public sealed record BikeState(float Speed, float Steer);

/// <summary>
/// How the bike responds to the player. It always tries to line up with the road: without steering, it turns back to
/// the direction of travel, so it follows the spine through every bend. Its velocity is its speed along its heading,
/// so steering moves it across the lanes as its heading turns.
/// </summary>
public static class Bike
{
    /// <summary>The bike at the start of a journey: at its start speed, in line with the road.</summary>
    public static BikeState Start(BikeSettings settings) => new(settings.Sanitized().StartSpeed, 0);

    /// <summary>The bike <paramref name="delta"/> seconds after <paramref name="state"/>, given <paramref name="input"/>.</summary>
    public static BikeState Step(BikeState state, BikeInput input, TravelDirection direction, BikeSettings settings, float delta)
    {
        var s = settings.Sanitized();
        var dt = MathF.Max(delta, 0);

        var throttle = Throttle(input, direction);
        var change = throttle > 0 ? s.Acceleration * throttle
            : throttle < 0 ? s.Braking * throttle
            : -s.Drag;
        var speed = Math.Clamp(state.Speed + change * dt, 0, s.MaxSpeed);

        var target = Math.Clamp(input.Vertical, -1, 1) * s.MaxSteerAngle;
        var step = s.SteerRate * dt;
        var steer = MathF.Abs(target - state.Steer) <= step ? target : state.Steer + MathF.Sign(target - state.Steer) * step;

        return new BikeState(speed, steer);
    }

    /// <summary>
    /// How hard the rider asks the bike to go, from −1 (full brake) to 1 (full throttle): the horizontal
    /// <paramref name="input"/> towards the <paramref name="direction"/> of travel, plus the pedals, which do not depend
    /// on the direction. Together they never go past full throttle or full brake.
    /// </summary>
    public static float Throttle(BikeInput input, TravelDirection direction) =>
        Math.Clamp(Math.Clamp(input.Horizontal, -1, 1) * direction.Sign() + Math.Clamp(input.Pedals, -1, 1), -1, 1);

    /// <summary>
    /// The bike after something it ran into held it back: its speed becomes what it actually made along its
    /// <paramref name="heading"/>, the <paramref name="actualVelocity"/> it moved with on the ground plane. A contact
    /// only ever slows it down, never below a standstill, and leaves its steer as it was; from there it has to
    /// accelerate again.
    /// </summary>
    public static BikeState Collide(BikeState state, Vector2 actualVelocity, Vector2 heading) =>
        state with { Speed = Math.Clamp(Vector2.Dot(actualVelocity, heading), 0, state.Speed) };

    /// <summary>
    /// The unit direction the bike faces, on the ground plane, where the spine runs along <paramref name="tangent"/>
    /// with <paramref name="normal"/> towards screen up.
    /// </summary>
    public static Vector2 Heading(BikeState state, Vector2 tangent, Vector2 normal, TravelDirection direction) =>
        tangent * (direction.Sign() * MathF.Cos(state.Steer)) + normal * MathF.Sin(state.Steer);

    /// <summary>
    /// How far the rider turns the bike, as seen from the saddle: from −1 (fully to the rider's right) to 1 (fully to
    /// the rider's left), its steer as a share of <see cref="BikeSettings.MaxSteerAngle"/>. Screen up is the rider's left
    /// when riding to the right and their right when riding to the left. A bike that cannot steer never turns.
    /// </summary>
    public static float Turn(BikeState state, TravelDirection direction, BikeSettings settings)
    {
        var max = settings.Sanitized().MaxSteerAngle;
        if (max <= 0)
            return 0;
        return Math.Clamp(state.Steer / max, -1, 1) * direction.Sign();
    }

    /// <summary>The bike's velocity on the ground plane: its speed along its <see cref="Heading"/>.</summary>
    public static Vector2 Velocity(BikeState state, Vector2 tangent, Vector2 normal, TravelDirection direction) =>
        Heading(state, tangent, normal, direction) * state.Speed;
}
