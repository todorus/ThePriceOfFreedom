#nullable enable
using System.Text;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Writes values that <see cref="DomainEventJsonExtensions"/> cannot know about, such as engine types, so the
/// serializer stays plain .NET. Pass one to <see cref="DomainEventJsonExtensions.ToJson"/>.
/// </summary>
public interface ITelemetryValueFormatter
{
    /// <summary>
    /// Appends <paramref name="value"/> as JSON and returns true, or appends nothing and returns false to leave
    /// it to the serializer.
    /// </summary>
    bool TryAppend(StringBuilder json, object value);
}
