namespace InteractiveFiction.Driving.Models;

/// <summary>Picks the sign that hangs in one slot of one gantry, out of a collection, the same in every run.</summary>
public static class SignPick
{
    /// <summary>
    /// Which of <paramref name="count"/> signs hangs in <paramref name="slot"/> of the gantry with
    /// <paramref name="seed"/>; null when there are none to pick from.
    /// </summary>
    public static int? Index(int seed, int slot, int count)
    {
        if (count <= 0)
            return null;
        // Mixed by hand rather than with HashCode, which differs from one run to the next.
        var mixed = unchecked((seed * 73856093) ^ (slot * 19349663 + 83492791));
        return new Random(mixed).Next(count);
    }
}
