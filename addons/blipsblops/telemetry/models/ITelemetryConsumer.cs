using System;
using System.Collections.Generic;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Abstraction for telemetry output destinations.
/// Implementations handle their own I/O, buffering, or network transport.
/// </summary>
public interface ITelemetryConsumer : IDisposable
{
    /// <summary>
    /// Receive a batch of entries. Called on flush.
    /// </summary>
    void OnEntries(IReadOnlyList<TelemetryEntry> entries);
}
