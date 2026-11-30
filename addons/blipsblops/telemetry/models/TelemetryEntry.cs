namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Lightweight, immutable record that carries one serialized domain event.
/// Not an IDomainEvent — never touches the event bus.
/// </summary>
public readonly record struct TelemetryEntry(
    int Tick,
    double Time,
    string EventType,
    string Payload
);
