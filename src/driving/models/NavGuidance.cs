namespace InteractiveFiction.Driving.Models;

/// <summary>A reroute under way: the nav display working out the way back after the bike took a wrong fork.</summary>
/// <param name="ForkId">The split whose wrong fork the bike took.</param>
/// <param name="From">The path distance where the bike came out of the wrong fork's leg, and the reroute started.</param>
/// <param name="Elapsed">How many seconds the reroute has run.</param>
public sealed record Reroute(int ForkId, float From, float Elapsed);

/// <summary>
/// What the nav display guides the bike with as it rides: what <see cref="RouteNavigation"/> shows, except for a
/// while after the bike comes out of the leg of a wrong fork. Then it is rerouting, and shows only that, until
/// <see cref="RerouteSeconds"/> have passed or the bike has ridden <see cref="RerouteDistance"/> on, whichever comes
/// first. It never reroutes past the next split, so the bike never comes to one without being shown its lanes.
/// </summary>
/// <remarks>
/// It is told how far the bike has ridden and how much time has passed (<see cref="Advance"/>); it reads no clock.
/// </remarks>
/// <param name="RerouteSeconds">How long, at most, a reroute takes.</param>
/// <param name="RerouteDistance">How far, in metres past the leg's end, the bike rides at most while it reroutes.</param>
public sealed record NavGuidance(float RerouteSeconds, float RerouteDistance)
{
    /// <summary>The split whose wrong fork was rerouted last, so each wrong fork is rerouted once.</summary>
    public int? HandledFork { get; init; }

    /// <summary>The reroute under way, if one is.</summary>
    public Reroute? Active { get; init; }

    /// <summary>Whether the nav display is rerouting.</summary>
    public bool Rerouting => Active is not null;

    /// <summary>
    /// The guidance once the bike on <paramref name="drive"/> is at <paramref name="path"/>, and
    /// <paramref name="seconds"/> more have passed. A reroute starts as the bike comes out of the leg of a wrong fork,
    /// and ends at its time or distance limit, or at the next split.
    /// </summary>
    public NavGuidance Advance(Drive drive, float path, float seconds)
    {
        var at = float.IsFinite(path) ? path : 0;
        var leg = RouteNavigation.LastLeg(drive);
        var guidance = this;
        if (leg is { Wrong: true } wrong && at >= wrong.End && wrong.Fork.Id != HandledFork)
            guidance = guidance with { HandledFork = wrong.Fork.Id, Active = new Reroute(wrong.Fork.Id, wrong.End, 0) };
        else if (Active is { } active)
            guidance = guidance with { Active = active with { Elapsed = active.Elapsed + MathF.Max(seconds, 0) } };

        if (guidance.Active is not { } reroute)
            return guidance;

        var over = reroute.Elapsed >= RerouteSeconds
            || at - reroute.From >= RerouteDistance
            || leg?.Fork.Id != reroute.ForkId
            || drive.Progress.NextForkAt is { } forkAt && at >= forkAt;
        return over ? guidance with { Active = null } : guidance;
    }

    /// <summary>What the nav display shows for a bike at <paramref name="path"/> on <paramref name="drive"/>.</summary>
    public NavReadout Readout(Drive drive, float path) =>
        Rerouting ? NavReadout.Rerouted : RouteNavigation.Next(drive, path);
}
