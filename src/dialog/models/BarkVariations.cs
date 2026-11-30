namespace InteractiveFiction.Dialog.Models;

/// <summary>
/// Picks which of a bark's variations plays: the one a story asks for (<c>#bark: bye-2</c>), counting from 1 as
/// writers do, or a random one when it asks for none (<c>#bark: bye</c>).
/// </summary>
public static class BarkVariations
{
    /// <summary>The index, from 0, of the variation to play.</summary>
    /// <param name="count">How many variations the bark has; at least 1.</param>
    /// <param name="variation">
    /// The variation asked for, counting from 1. One out of range is the nearest there is: 0 or less is the first,
    /// past the last is the last. <c>null</c> for a random one.
    /// </param>
    /// <param name="random">Where a random pick comes from, so it can be seeded.</param>
    public static int Pick(int count, int? variation, Random random)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentNullException.ThrowIfNull(random);

        // In long, so int.MinValue does not overflow on the way to an index.
        return variation is { } asked ? (int)Math.Clamp((long)asked - 1, 0, count - 1) : random.Next(count);
    }
}
