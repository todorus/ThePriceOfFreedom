using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Models;

/// <summary>
/// A batch of changes to the world, made from one revision and committed together. Reads see every change made
/// so far in the batch, whichever feature made it. Committing hands <see cref="Changes"/> and
/// <see cref="BaseRevision"/> to the world state's owner, which merges them into the latest world.
/// </summary>
public sealed record WorldTransaction
{
    /// <summary>A transaction without changes, starting from <paramref name="world"/> at <paramref name="baseRevision"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="baseRevision"/> is negative.</exception>
    public WorldTransaction(GameWorld world, long baseRevision)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfNegative(baseRevision);

        World = world;
        BaseRevision = baseRevision;
        BaseNow = world.Now;
    }

    /// <summary>The revision of the world this transaction started from.</summary>
    public long BaseRevision { get; }

    /// <summary>The time of the world this transaction started from.</summary>
    public uint BaseNow { get; }

    /// <summary>The world with every change of this transaction applied.</summary>
    public GameWorld World { get; private init; }

    /// <summary>The latest value of every changed instance, in the order they were first changed.</summary>
    public ImmutableList<IIdentifiable> Changes { get; private init; } = ImmutableList<IIdentifiable>.Empty;

    /// <summary>What made the changes, such as <c>give_item("hero", "coin", 5)</c>, in the order made.</summary>
    public ImmutableList<string> Calls { get; private init; } = ImmutableList<string>.Empty;

    /// <summary>
    /// How far this transaction moved time, net of every advance and of stopping at 0. Committed as a step count rather
    /// than a time, so advances from several sources add up.
    /// </summary>
    public int TimeAdvance => checked((int)((long)World.Now - BaseNow));

    public bool HasChanges => !Changes.IsEmpty || TimeAdvance != 0;

    /// <summary>The transaction with time moved by <paramref name="value"/> steps; see <see cref="GameWorld.AdvanceTime"/>.</summary>
    public WorldTransaction AdvanceTime(int value) => this with { World = World.AdvanceTime(value) };

    /// <summary>The transaction with <paramref name="value"/> as the instance with its type and id.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <c>null</c>.</exception>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold the value's runtime type.</exception>
    public WorldTransaction Set(IIdentifiable value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var world = World.Set(value);
        var key = WorldEntityKey.Of(value);
        var index = Changes.FindIndex(change => WorldEntityKey.Of(change) == key);
        var changes = index < 0 ? Changes.Add(value) : Changes.SetItem(index, value);
        return this with { World = world, Changes = changes };
    }

    /// <summary>The transaction with <paramref name="call"/> added to <see cref="Calls"/>.</summary>
    public WorldTransaction Record(string call)
    {
        ArgumentNullException.ThrowIfNull(call);

        return this with { Calls = Calls.Add(call) };
    }

    public bool Equals(WorldTransaction? other) =>
        other is not null &&
        BaseRevision == other.BaseRevision &&
        BaseNow == other.BaseNow &&
        World.Equals(other.World) &&
        Changes.SequenceEqual(other.Changes) &&
        Calls.SequenceEqual(other.Calls);

    public override int GetHashCode() =>
        HashCode.Combine(BaseRevision, World, Changes.Count, Calls.Count);
}
