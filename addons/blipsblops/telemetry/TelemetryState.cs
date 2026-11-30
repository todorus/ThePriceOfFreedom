using System.Collections.Generic;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Pure data: telemetry buffer, consumer list, and flush configuration.
/// No mutation methods — TelemetrySystem is the only actor that mutates this state.
/// </summary>
public class TelemetryState
{
    /// <summary>Buffered entries waiting to be flushed to consumers.</summary>
    public List<TelemetryEntry> Buffer { get; set; } = new();

    /// <summary>Registered consumers that receive flushed batches.</summary>
    public List<ITelemetryConsumer> Consumers { get; set; } = new();

    /// <summary>
    /// Number of ticks between flushes. 1 = flush every tick (real-time, higher I/O).
    /// Higher values reduce I/O at the cost of delayed writes. Default: 1 for development.
    /// </summary>
    public int FlushIntervalTicks { get; set; } = 1;

    /// <summary>Ticks elapsed since last flush.</summary>
    public int TicksSinceFlush { get; set; }

    /// <summary>Whether telemetry capture is active.</summary>
    public bool Enabled { get; set; } = true;
}
