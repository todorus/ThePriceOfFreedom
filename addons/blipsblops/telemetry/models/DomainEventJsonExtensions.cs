#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using BlipsAndBlops.EventBus.Model;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Extension method that serializes any <see cref="IDomainEvent"/> to a flat JSON object
/// using reflection. Lives in the telemetry package so domain event code stays clean.
/// It knows only plain .NET values; engine types (Godot vectors, resources, objects) are written by an
/// <see cref="ITelemetryValueFormatter"/> passed in by the host.
/// </summary>
public static class DomainEventJsonExtensions
{
    private static readonly Dictionary<Type, PropertyInfo[]> PropertyCache = new();

    /// <summary>
    /// Serializes the public properties of the event (excluding <c>Time</c>) to a JSON object string.
    /// </summary>
    /// <param name="evt">The event to serialize.</param>
    /// <param name="formatter">Consulted first for every value that is not null, a bool or a string.</param>
    public static string ToJson(this IDomainEvent evt, ITelemetryValueFormatter? formatter = null)
    {
        if (evt is ITelemetrySerializable serializable)
        {
            var compact = new StringBuilder();
            AppendJsonValue(compact, serializable, formatter);
            return compact.ToString();
        }
        var props = PropertiesOf(evt.GetType());

        var sb = new StringBuilder();
        sb.Append('{');

        bool first = true;
        foreach (var prop in props)
        {
            if (prop.Name == "Time") continue;

            if (!first) sb.Append(',');
            first = false;

            sb.Append('"').Append(prop.Name).Append('"').Append(':');
            var value = prop.GetValue(evt);
            AppendJsonValue(sb, value, formatter);
        }

        sb.Append('}');
        return sb.ToString();
    }

    private static PropertyInfo[] PropertiesOf(Type type)
    {
        if (!PropertyCache.TryGetValue(type, out var props))
        {
            props = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            PropertyCache[type] = props;
        }
        return props;
    }

    private static void AppendJsonValue(StringBuilder sb, object? value, ITelemetryValueFormatter? formatter)
    {
        if (value is not (null or bool or string) && formatter is not null && formatter.TryAppend(sb, value))
            return;

        switch (value)
        {
            case null:
                sb.Append("null");
                break;

            case bool b:
                sb.Append(b ? "true" : "false");
                break;

            case string s:
                AppendJsonString(sb, s);
                break;

            case Guid g:
                AppendJsonString(sb, g.ToString("N")[..8]);
                break;

            case Enum e:
                AppendJsonString(sb, e.ToString());
                break;

            case IIdentifiable identifiable:
                AppendJsonString(sb, identifiable.Id);
                break;

            case System.Numerics.Vector3 v:
                sb.Append('{');
                sb.Append("\"X\":").Append(Format(v.X)).Append(',');
                sb.Append("\"Y\":").Append(Format(v.Y)).Append(',');
                sb.Append("\"Z\":").Append(Format(v.Z));
                sb.Append('}');
                break;

            case IDictionary dictionary:
                sb.Append('{');
                bool firstEntry = true;
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (!firstEntry) sb.Append(',');
                    firstEntry = false;
                    AppendJsonString(sb, entry.Key?.ToString() ?? "null");
                    sb.Append(':');
                    AppendJsonValue(sb, entry.Value, formatter);
                }
                sb.Append('}');
                break;

            case IList list:
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    AppendJsonValue(sb, list[i], formatter);
                }
                sb.Append(']');
                break;

            case IEnumerable enumerable:
                sb.Append('[');
                bool firstItem = true;
                foreach (object? item in enumerable)
                {
                    if (!firstItem) sb.Append(',');
                    firstItem = false;
                    AppendJsonValue(sb, item, formatter);
                }
                sb.Append(']');
                break;

            case ITelemetrySerializable serializable:
                sb.Append('{');
                bool firstProperty = true;
                foreach (var property in serializable.GetTelemetryProperties())
                {
                    if (!firstProperty) sb.Append(',');
                    firstProperty = false;
                    AppendJsonString(sb, property.Key);
                    sb.Append(':');
                    AppendJsonValue(sb, property.Value, formatter);
                }
                sb.Append('}');
                break;

            case IFormattable f:
                // Handles int, float, double, etc. Check if numeric.
                if (IsNumericType(value.GetType()))
                    sb.Append(f.ToString(null, CultureInfo.InvariantCulture));
                else
                    AppendJsonString(sb, f.ToString(null, CultureInfo.InvariantCulture));
                break;

            default:
                // For wrapper structs with a single Value property (e.g. SquadId, UnitId),
                // unwrap and serialize the inner value.
                var innerProp = value.GetType().GetProperty("Value", BindingFlags.Public | BindingFlags.Instance);
                if (innerProp != null && value.GetType().IsValueType)
                {
                    AppendJsonValue(sb, innerProp.GetValue(value), formatter);
                }
                // A summary built inline, such as a resolution's list of hacks, is an anonymous object:
                // its properties are exactly what it was built to report.
                else if (IsAnonymous(value.GetType()))
                {
                    sb.Append('{');
                    bool firstField = true;
                    foreach (var property in PropertiesOf(value.GetType()))
                    {
                        if (!firstField) sb.Append(',');
                        firstField = false;
                        AppendJsonString(sb, property.Name);
                        sb.Append(':');
                        AppendJsonValue(sb, property.GetValue(value), formatter);
                    }
                    sb.Append('}');
                }
                else
                {
                    // Print type name so it's clear what still needs IIdentifiable.
                    AppendJsonString(sb, $"<{value.GetType().Name}>");
                }
                break;
        }
    }

    private static bool IsAnonymous(Type type) =>
        type.IsDefined(typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute), false) &&
        type.Name.Contains("AnonymousType", StringComparison.Ordinal);

    /// <summary>Appends <paramref name="s"/> as a JSON string literal, escaped, or <c>null</c>.</summary>
    public static void AppendJsonString(StringBuilder sb, string? s)
    {
        if (s == null)
        {
            sb.Append("null");
            return;
        }
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"':  sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n");  break;
                case '\r': sb.Append("\\r");  break;
                case '\t': sb.Append("\\t");  break;
                case '\b': sb.Append("\\b");  break;
                case '\f': sb.Append("\\f");  break;
                default:
                    if (char.IsControl(c))
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    else
                        sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
    }

    /// <summary>Formats <paramref name="v"/> as a JSON number, culture-invariant.</summary>
    public static string Format(float v) => v.ToString("G", CultureInfo.InvariantCulture);

    private static bool IsNumericType(Type t) =>
        t == typeof(int) || t == typeof(long) || t == typeof(float) ||
        t == typeof(double) || t == typeof(decimal) || t == typeof(short) ||
        t == typeof(byte) || t == typeof(uint) || t == typeof(ulong) ||
        t == typeof(ushort) || t == typeof(sbyte);
}
