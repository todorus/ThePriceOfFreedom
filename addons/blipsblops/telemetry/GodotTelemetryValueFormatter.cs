#nullable enable
using System.Text;
using Godot;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Writes Godot values in telemetry: vectors as <c>{"X":…}</c> objects, resources and other
/// <see cref="GodotObject"/>s as a placeholder carrying their instance id.
/// </summary>
public sealed class GodotTelemetryValueFormatter : ITelemetryValueFormatter
{
    public static readonly GodotTelemetryValueFormatter Instance = new();

    private GodotTelemetryValueFormatter()
    {
    }

    public bool TryAppend(StringBuilder json, object value)
    {
        switch (value)
        {
            case Vector3 v:
                json.Append('{');
                json.Append("\"X\":").Append(DomainEventJsonExtensions.Format(v.X)).Append(',');
                json.Append("\"Y\":").Append(DomainEventJsonExtensions.Format(v.Y)).Append(',');
                json.Append("\"Z\":").Append(DomainEventJsonExtensions.Format(v.Z));
                json.Append('}');
                return true;

            case Vector2 v:
                json.Append('{');
                json.Append("\"X\":").Append(DomainEventJsonExtensions.Format(v.X)).Append(',');
                json.Append("\"Y\":").Append(DomainEventJsonExtensions.Format(v.Y));
                json.Append('}');
                return true;

            case Resource r:
                DomainEventJsonExtensions.AppendJsonString(json, $"<Resource#{r.GetInstanceId()}>");
                return true;

            case GodotObject go:
                DomainEventJsonExtensions.AppendJsonString(json, $"<{go.GetType().Name}#{go.GetInstanceId()}>");
                return true;

            default:
                return false;
        }
    }
}
