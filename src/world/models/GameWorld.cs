using System.Collections.Immutable;
using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.World.Models;

/// <summary>
/// Every instance of every type the game world holds, such as all characters or all locations. The world knows
/// no feature: it is built with the types it holds, and features add their queries as extension methods in
/// their own <c>models/</c> folder. Instances are looked up by their <see cref="IIdentifiable.Id"/>, the id writers
/// use in scripts.
/// </summary>
/// <remarks>
/// The world never holds two instances of one type with the same id: <see cref="Set{T}"/> replaces the instance
/// with that id. Asking for a type the world was not built for throws <see cref="UnsupportedWorldTypeException"/>;
/// asking for an id it does not hold throws <see cref="UnknownWorldIdException"/>.
/// </remarks>
public sealed record GameWorld
{
    /// <summary>Every instance of each type, in the order first set.</summary>
    private ImmutableDictionary<Type, ImmutableList<IIdentifiable>> Store { get; init; }

    /// <summary>
    /// The current time, counted in steps from 0. The world gives it no meaning: features that know the day, such as
    /// the time feature, turn it into a time slot or a day.
    /// </summary>
    private uint time;

    /// <summary>An empty world that holds instances of these types.</summary>
    /// <exception cref="ArgumentNullException">The list or one of its types is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">A type is not <see cref="IIdentifiable"/>, or is listed twice.</exception>
    public GameWorld(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);

        var store = ImmutableDictionary.CreateBuilder<Type, ImmutableList<IIdentifiable>>();
        var order = ImmutableList.CreateBuilder<Type>();
        foreach (var type in types)
        {
            if (type is null)
                throw new ArgumentNullException(nameof(types), "The game world cannot hold a null type.");
            if (!typeof(IIdentifiable).IsAssignableFrom(type))
                throw new ArgumentException(
                    $"The game world can only hold identifiable types; {type.Name} is not {nameof(IIdentifiable)}.",
                    nameof(types));
            if (store.ContainsKey(type))
                throw new ArgumentException($"The game world is given {type.Name} more than once.", nameof(types));

            store.Add(type, ImmutableList<IIdentifiable>.Empty);
            order.Add(type);
        }

        Store = store.ToImmutable();
        Types = order.ToImmutable();
    }

    /// <inheritdoc cref="GameWorld(IEnumerable{Type})"/>
    public GameWorld(params Type[] types)
        : this((IEnumerable<Type>)types)
    {
    }

    /// <summary>The types this world holds, in the order it was built with.</summary>
    public ImmutableList<Type> Types { get; }

    /// <summary>The current time; 0 for a new world.</summary>
    public uint Now => time;

    /// <summary>
    /// A world in which time has moved by <paramref name="value"/> steps. A negative value moves it back, but never
    /// before 0; time also stops at <see cref="uint.MaxValue"/>. This world is left unchanged.
    /// </summary>
    public GameWorld AdvanceTime(int value)
    {
        var advanced = this with { };
        advanced.time = (uint)Math.Clamp((long)time + value, 0, uint.MaxValue);
        return advanced;
    }

    /// <summary>Whether this world was built to hold <typeparamref name="T"/>.</summary>
    public bool Holds<T>() where T : IIdentifiable => Holds(typeof(T));

    /// <summary>Whether this world was built to hold <paramref name="type"/>.</summary>
    public bool Holds(Type type) => Store.ContainsKey(type);

    /// <summary>The instance of <typeparamref name="T"/> with this id.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <typeparamref name="T"/>.</exception>
    /// <exception cref="UnknownWorldIdException">The world holds no <typeparamref name="T"/> with this id.</exception>
    public T Get<T>(string id) where T : IIdentifiable => (T)Get(typeof(T), id);

    /// <summary>
    /// The instance of <paramref name="type"/> with this id, for code that only knows the type at runtime, such as
    /// a feature that works with every type implementing one of its interfaces.
    /// </summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <paramref name="type"/>.</exception>
    /// <exception cref="UnknownWorldIdException">The world holds no <paramref name="type"/> with this id.</exception>
    public IIdentifiable Get(Type type, string id)
    {
        var instances = Instances(type);
        var index = IndexOf(instances, id);
        if (index < 0)
            throw new UnknownWorldIdException(type, id);

        return instances[index];
    }

    /// <summary>Whether the world holds a <typeparamref name="T"/> with this id.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <typeparamref name="T"/>.</exception>
    public bool Contains<T>(string id) where T : IIdentifiable => Contains(typeof(T), id);

    /// <summary>Whether the world holds a <paramref name="type"/> with this id.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <paramref name="type"/>.</exception>
    public bool Contains(Type type, string id) => IndexOf(Instances(type), id) >= 0;

    /// <summary>Every instance of <typeparamref name="T"/>, in the order they were first set.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <typeparamref name="T"/>.</exception>
    public ImmutableList<T> GetAll<T>() where T : IIdentifiable =>
        Instances(typeof(T)).Cast<T>().ToImmutableList();

    /// <summary>Every instance of <paramref name="type"/>, in the order they were first set.</summary>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <paramref name="type"/>.</exception>
    public ImmutableList<IIdentifiable> GetAll(Type type) => Instances(type);

    /// <summary>
    /// A world in which <paramref name="value"/> is the instance with its id. It replaces an instance with the
    /// same id in place, or else is added after the others. This world is left unchanged.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <c>null</c>.</exception>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold <typeparamref name="T"/>.</exception>
    public GameWorld Set<T>(T value) where T : IIdentifiable
    {
        ArgumentNullException.ThrowIfNull(value);

        return Set(typeof(T), value);
    }

    /// <summary>
    /// A world in which <paramref name="value"/> is the instance with its id, stored under its runtime type. This is
    /// <see cref="Set{T}"/> for code that holds a value without knowing its type at compile time, such as a list of
    /// changed instances of several types.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <c>null</c>.</exception>
    /// <exception cref="UnsupportedWorldTypeException">The world does not hold the value's runtime type.</exception>
    public GameWorld Set(IIdentifiable value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return Set(value.GetType(), value);
    }

    private GameWorld Set(Type type, IIdentifiable value)
    {
        var instances = Instances(type);
        var index = IndexOf(instances, value.Id);
        var updated = index < 0 ? instances.Add(value) : instances.SetItem(index, value);
        return this with { Store = Store.SetItem(type, updated) };
    }

    private ImmutableList<IIdentifiable> Instances(Type type) =>
        Store.TryGetValue(type, out var instances)
            ? instances
            : throw new UnsupportedWorldTypeException(type, Types);

    private static int IndexOf(ImmutableList<IIdentifiable> instances, string id) =>
        instances.FindIndex(instance => instance.Id == id);

    public bool Equals(GameWorld? other) =>
        other is not null &&
        time == other.time &&
        Types.SequenceEqual(other.Types) &&
        Types.All(type => Store[type].SequenceEqual(other.Store[type]));

    public override int GetHashCode() =>
        Types.Aggregate((int)time, (hash, type) => Store[type].Aggregate(HashCode.Combine(hash, type), HashCode.Combine));
}
