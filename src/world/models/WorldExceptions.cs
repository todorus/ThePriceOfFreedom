namespace InteractiveFiction.World.Models;

/// <summary>
/// Thrown when the <see cref="GameWorld"/> is asked for a type it was not built to hold. This is a programming
/// mistake: the composition root that builds the world must list every type the game's features use.
/// </summary>
public sealed class UnsupportedWorldTypeException : InvalidOperationException
{
    public UnsupportedWorldTypeException(Type type, IEnumerable<Type> held)
        : base($"The game world does not hold {type.Name}; it holds {Names(held)}.")
    {
        Type = type;
    }

    /// <summary>The type that was asked for.</summary>
    public Type Type { get; }

    private static string Names(IEnumerable<Type> types)
    {
        var names = types.Select(type => type.Name).ToList();
        return names.Count == 0 ? "nothing" : string.Join(", ", names);
    }
}

/// <summary>Thrown when the <see cref="GameWorld"/> holds no instance of a type with the id asked for.</summary>
public sealed class UnknownWorldIdException : KeyNotFoundException
{
    public UnknownWorldIdException(Type type, string id)
        : base($"The game world has no {type.Name} with the id \"{id}\".")
    {
        Type = type;
        Id = id;
    }

    /// <summary>The type that was asked for.</summary>
    public Type Type { get; }

    /// <summary>The id that was not found.</summary>
    public string Id { get; }
}
