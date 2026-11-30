using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Models;

/// <summary>
/// The latest <see cref="GameWorld"/> and its revision, as kept by the one node that owns the world state. Changes
/// arrive as the instances that changed and how far time moved, together with the revision they were based on. They
/// are merged into the latest world instance by instance, so changes to different instances never overwrite each
/// other, and time moves by the step count, so advances from several sources add up.
/// </summary>
/// <remarks>
/// Nothing is locked. When a change replaces an instance that someone else changed after the change's base
/// revision, the change still wins (last write wins), and <see cref="Apply"/> reports the instance as a conflict
/// so it can be traced in telemetry.
/// </remarks>
public sealed record WorldLedger
{
    /// <summary>A ledger at revision 0 for the world as it starts.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is <c>null</c>.</exception>
    public WorldLedger(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        World = world;
    }

    /// <summary>The latest world.</summary>
    public GameWorld World { get; private init; }

    /// <summary>How many changes have been applied; 0 for the world as it starts.</summary>
    public long Revision { get; private init; }

    /// <summary>The revision that last changed each instance.</summary>
    private ImmutableDictionary<WorldEntityKey, long> LastChanged { get; init; } =
        ImmutableDictionary<WorldEntityKey, long>.Empty;

    /// <summary>
    /// The ledger with <paramref name="world"/> in place of the latest world, as one new revision, such as the world as
    /// it starts for a new game. The revision keeps rising, so a reader that keeps the newest revision takes the reset
    /// world over any it held. No instance counts as changed since, so a later change is never a conflict with one
    /// made before the reset.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is <c>null</c>.</exception>
    public WorldLedger Reset(GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        return this with
        {
            World = world,
            Revision = Revision + 1,
            LastChanged = ImmutableDictionary<WorldEntityKey, long>.Empty,
        };
    }

    /// <summary>
    /// Merges <paramref name="changes"/> into the latest world and moves time by <paramref name="timeAdvance"/> steps,
    /// as one new revision. Each change replaces the instance with its type and id, or is added if there is none. No
    /// changes and no time advance leave the ledger as it is.
    /// </summary>
    /// <param name="changes">The changed instances, each stored under its runtime type.</param>
    /// <param name="basedOn">The revision the changes were made from.</param>
    /// <param name="timeAdvance">How many steps time moved; see <see cref="GameWorld.AdvanceTime"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="changes"/> or one of them is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="basedOn"/> is negative or a revision that does not exist yet.</exception>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold the type of a change.</exception>
    public WorldCommit Apply(IEnumerable<IIdentifiable> changes, long basedOn, int timeAdvance = 0)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentOutOfRangeException.ThrowIfNegative(basedOn);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(basedOn, Revision);

        var list = changes.ToImmutableList();
        if (list.IsEmpty && timeAdvance == 0)
            return new WorldCommit(this, ImmutableList<WorldEntityKey>.Empty);

        var revision = Revision + 1;
        var world = World.AdvanceTime(timeAdvance);
        var lastChanged = LastChanged;
        var conflicts = ImmutableList.CreateBuilder<WorldEntityKey>();
        foreach (var change in list)
        {
            ArgumentNullException.ThrowIfNull(change, nameof(changes));

            var key = WorldEntityKey.Of(change);
            if (lastChanged.TryGetValue(key, out var changedAt) && changedAt > basedOn && changedAt < revision &&
                !conflicts.Contains(key))
                conflicts.Add(key);

            world = world.Set(change);
            lastChanged = lastChanged.SetItem(key, revision);
        }

        var ledger = this with { World = world, Revision = revision, LastChanged = lastChanged };
        return new WorldCommit(ledger, conflicts.ToImmutable());
    }
}

/// <summary>The result of <see cref="WorldLedger.Apply"/>.</summary>
/// <param name="Ledger">The ledger with the changes applied.</param>
/// <param name="Conflicts">
/// Instances the change replaced although they had changed after its base revision, in the order changed. Empty
/// when nobody else touched them.
/// </param>
public sealed record WorldCommit(WorldLedger Ledger, ImmutableList<WorldEntityKey> Conflicts);

/// <summary>An instance of the world by its type and id.</summary>
public readonly record struct WorldEntityKey(Type Type, string Id)
{
    public static WorldEntityKey Of(IIdentifiable value) => new(value.GetType(), value.Id);

    public override string ToString() => $"{Type.Name} \"{Id}\"";
}
