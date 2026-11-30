using System.Collections.Generic;
using System.Text;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Telemetry;

namespace BlipsAndBlops.Tests.telemetry.models;

public sealed class DomainEventJsonExtensionsTests
{
    [Fact]
    public void ToJson_SerializesOptedInValuesRecursivelyAndEscapesNamesAndStrings()
    {
        var evt = new ValueEvent(new TelemetryValue(
        [
            new("quoted\"name", "line one\nline two\\end\t\u0001"),
            new("Nested", new TelemetryValue([new("Enabled", true)])),
            new("Items", new object?[] { 3, null, "value" }),
        ]));

        Assert.Equal(
            "{\"Value\":{\"quoted\\\"name\":\"line one\\nline two\\\\end\\t\\u0001\",\"Nested\":{\"Enabled\":true},\"Items\":[3,null,\"value\"]}}",
            evt.ToJson());
    }

    [Fact]
    public void ToJson_KeepsPlaceholderForValuesThatDoNotOptIn()
    {
        Assert.Equal("{\"Value\":\"<UnsupportedValue>\"}", new ValueEvent(new UnsupportedValue()).ToJson());
    }

    [Fact]
    public void ToJson_WritesIdentifiablesAsTheirIdAndEnumsAsTheirName()
    {
        var evt = new NamedEvent(new Thing(new ThingId("thing-1")), Shade.Dark, 4.5);

        Assert.Equal("{\"Subject\":\"thing-1\",\"Shade\":\"Dark\"}", evt.ToJson());
    }

    [Fact]
    public void ToJson_LetsTheFormatterWriteValuesFirst_AtAnyDepth()
    {
        var evt = new ValueEvent(new object?[] { new Point(1, 2), new Dictionary<string, object?> { ["At"] = new Point(3, 4) } });

        Assert.Equal("{\"Value\":[[1,2],{\"At\":[3,4]}]}", evt.ToJson(new PointFormatter()));
    }

    [Fact]
    public void ToJson_KeepsNullsBoolsAndStringsFromTheFormatter()
    {
        var evt = new ValueEvent(new object?[] { null, true, "text", 5 });

        Assert.Equal("{\"Value\":[null,true,\"text\",\"claimed\"]}", evt.ToJson(new ClaimEverythingFormatter()));
    }

    private sealed record ValueEvent(object Value) : IDomainEvent;

    private sealed record NamedEvent(Thing Subject, Shade Shade, double Time) : IDomainEvent;

    private sealed record ThingId(string Value)
    {
        public override string ToString() => Value;
    }

    private sealed record Thing(ThingId Id) : IIdentifiable<ThingId>;

    private enum Shade
    {
        Light,
        Dark,
    }

    private sealed record UnsupportedValue;

    private sealed record TelemetryValue(
        IReadOnlyList<KeyValuePair<string, object?>> Properties) : ITelemetrySerializable
    {
        public IReadOnlyList<KeyValuePair<string, object?>> GetTelemetryProperties() => Properties;
    }

    private sealed record Point(int X, int Y);

    private sealed class PointFormatter : ITelemetryValueFormatter
    {
        public bool TryAppend(StringBuilder json, object value)
        {
            if (value is not Point point)
                return false;
            json.Append('[').Append(point.X).Append(',').Append(point.Y).Append(']');
            return true;
        }
    }

    private sealed class ClaimEverythingFormatter : ITelemetryValueFormatter
    {
        public bool TryAppend(StringBuilder json, object value)
        {
            if (value is object?[])
                return false;
            DomainEventJsonExtensions.AppendJsonString(json, "claimed");
            return true;
        }
    }
}
