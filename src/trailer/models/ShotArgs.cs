using System.Collections.Immutable;

namespace InteractiveFiction.Trailer.Models;

/// <summary>
/// What the shot scene is asked to do from the command line, after <c>--</c>: <c>--capture-all</c> captures every shot,
/// <c>--shot=&lt;name&gt;</c> (as often as needed) captures the shots named, and either quits once done unless
/// <c>--stay</c> is given too.
/// </summary>
public sealed record ShotArgs(bool CaptureAll, ImmutableList<string> Shots, bool Stay)
{
    /// <summary>Nothing asked: the scene waits for the keys.</summary>
    public static readonly ShotArgs None = new(false, [], false);

    /// <summary>Whether shots are to be captured as soon as the scene is ready.</summary>
    public bool Batch => CaptureAll || Shots.Count > 0;

    /// <summary>Whether the scene quits once the batch is captured.</summary>
    public bool Quit => Batch && !Stay;

    /// <summary>Whether the batch captures the shot called <paramref name="name"/>.</summary>
    public bool Captures(string name) => CaptureAll || Shots.Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>The arguments <paramref name="args"/> ask for; any it does not know are ignored.</summary>
    public static ShotArgs Parse(IEnumerable<string> args)
    {
        var all = false;
        var stay = false;
        var shots = ImmutableList.CreateBuilder<string>();
        foreach (var arg in args)
        {
            if (string.Equals(arg, "--capture-all", StringComparison.OrdinalIgnoreCase))
                all = true;
            else if (string.Equals(arg, "--stay", StringComparison.OrdinalIgnoreCase))
                stay = true;
            else if (arg.StartsWith("--shot=", StringComparison.OrdinalIgnoreCase) && arg.Length > "--shot=".Length)
                shots.Add(arg["--shot=".Length..]);
        }

        return new ShotArgs(all, shots.ToImmutable(), stay);
    }
}
