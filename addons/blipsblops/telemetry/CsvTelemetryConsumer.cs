using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Writes telemetry entries to a per-session append-only CSV file.
/// In editor runs: res://telemetry/ (project subfolder, easy to find).
/// In exported builds: user://telemetry/ (OS app-data folder, since res:// is read-only).
/// </summary>
public class CsvTelemetryConsumer : ITelemetryConsumer
{
    private readonly FileAccess _file;

    public CsvTelemetryConsumer()
    {
        // Prefer project subfolder in editor (writable); fall back to user:// in exports.
        var dir = OS.HasFeature("editor") ? "res://telemetry" : "user://telemetry";
        DirAccess.MakeDirRecursiveAbsolute(dir);

        var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HHmmss");
        var path = $"{dir}/session_{timestamp}.csv";
        _file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        _file.StoreLine("Tick,Time,EventType,Payload");
        _file.Flush();
    }

    public void OnEntries(IReadOnlyList<TelemetryEntry> entries)
    {
        foreach (var entry in entries)
        {
            var escapedPayload = entry.Payload.Replace("\"", "\"\"");
            var time = entry.Time.ToString(CultureInfo.InvariantCulture);
            _file.StoreLine($"{entry.Tick},{time},{entry.EventType},\"{escapedPayload}\"");
        }
        _file.Flush();
    }

    public void Dispose()
    {
        _file?.Flush();
        _file?.Dispose();
    }

}
