namespace BlipsAndBlops.EventBus.Model;

/// <summary>
/// Provides a short string identifier and type tag for domain objects.
/// Used by the telemetry serializer to emit a compact id instead of
/// recursively serializing the entire object graph.
/// </summary>
public interface IIdentifiable
{
    string Id { get; }
}

/// <summary>
/// Generic variant that derives <see cref="IIdentifiable.IdType"/> from <typeparamref name="TId"/>
/// and provides a default <see cref="IIdentifiable.Id"/> via ToString().
/// Models whose id property is already named <c>Id</c> with type <typeparamref name="TId"/>
/// satisfy the interface with no extra code.
/// </summary>
public interface IIdentifiable<TId> : IIdentifiable
{
    new TId Id { get; }
    string IIdentifiable.Id => Id?.ToString() ?? "null";
}
