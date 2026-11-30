namespace InteractiveFiction.Driving.Models;

/// <summary>A part of a drive that is laid out from its own seed, taken from the drive's (<see cref="DriveSeed"/>).</summary>
public enum DriveSeedPart
{
    /// <summary>How the highway weaves (<see cref="SpineSettings.Seed"/>).</summary>
    Spine,

    /// <summary>Which fork of each split is correct (<see cref="RoutePlanner.Evenly"/>).</summary>
    Forks,

    /// <summary>How every branch joins up again (<see cref="JunctionSettings.Seed"/>).</summary>
    Junction,

    /// <summary>The traffic's formation, behaviour and car types (<see cref="TrafficSettings.Seed"/>).</summary>
    Traffic,

    /// <summary>Where the gantries stand, and their signs (<see cref="GantrySettings.Seed"/>).</summary>
    Gantries,

    /// <summary>The towers along the highway (<see cref="SkylineSettings.Seed"/>).</summary>
    Skyline,
}

/// <summary>
/// Every drive is laid out from one seed, picked when it starts. Each part of it takes its own seed from that one, so
/// the parts never share a seed, and the same drive seed always gives the same drive. The seed never decides how long
/// the drive is or how many forks it has, nor where they are: the drive is asked for those.
/// </summary>
public static class DriveSeed
{
    /// <summary>The seed of <paramref name="part"/> of the drive seeded with <paramref name="seed"/>; never negative.</summary>
    public static int For(int seed, DriveSeedPart part)
    {
        var x = Mix((ulong)(uint)seed ^ 0x9E3779B97F4A7C15UL);
        x = Mix(x ^ ((ulong)part + 1) * 0xD6E8FEB86659FD93UL);
        return (int)(x >> 33);
    }

    /// <summary>The SplitMix64 finalizer.</summary>
    private static ulong Mix(ulong x)
    {
        x = unchecked(x + 0x9E3779B97F4A7C15UL);
        x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL);
        x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL);
        return x ^ (x >> 31);
    }
}
