using System.Collections.Generic;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Provides an ordered set of properties for structured telemetry serialization.
/// Property names must be unique, and property values must be supported by the telemetry serializer.
/// </summary>
public interface ITelemetrySerializable
{
    IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties();
}
