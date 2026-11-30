namespace InteractiveFiction.Driving.Models;

/// <summary>
/// What a drive becomes on either side of its open split: the drive once the bike has taken that fork, the road built
/// on from it and the road far behind dropped, and what that fork was. Both are known as soon as the split is built,
/// long before the bike reaches it, so everything that follows from the road can be worked out ahead, off the main
/// thread, for both sides; taking the fork then only picks one.
/// </summary>
/// <param name="Near">The drive once the bike takes the fork towards screen down, and what it was.</param>
/// <param name="Far">The drive once the bike takes the fork towards screen up, and what it was.</param>
public sealed record ForkOutcomes((Drive Drive, ForkTaken Fork) Near, (Drive Drive, ForkTaken Fork) Far)
{
    /// <summary>The drive, and the fork, once the bike takes <paramref name="side"/>.</summary>
    public (Drive Drive, ForkTaken Fork) For(ForkSide side) => side == ForkSide.Near ? Near : Far;
}
