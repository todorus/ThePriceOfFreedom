namespace InteractiveFiction.World.Models;

/// <summary>
/// A configuration mistake the designer should fix. None of them break the game; a warning describes how the
/// game behaves differently from what was probably intended. Each feature defines and raises its own warnings.
/// </summary>
public abstract record WorldWarning
{
    public abstract string Message { get; }

    public sealed override string ToString() => Message;
}

/// <summary>
/// Two authored slots, locations, characters or item types share an id. The world holds one instance per id,
/// so only the first is used.
/// </summary>
public sealed record DuplicateId(string Kind, string Id) : WorldWarning
{
    public override string Message => $"More than one {Kind} has the id \"{Id}\"; only the first is used.";

    /// <summary>A warning for every id that appears more than once, in order of first appearance.</summary>
    public static IEnumerable<DuplicateId> In(string kind, IEnumerable<string> ids) =>
        ids.GroupBy(id => id)
            .Where(group => group.Count() > 1)
            .Select(group => new DuplicateId(kind, group.Key));
}
