#nullable enable
using System.Collections.Generic;
using BlipsAndBlops.EventBus.Model;

namespace BlipsAndBlops.Telemetry;

/// <summary>
/// Passive observer system that captures every domain event via the EventBusNode
/// global hook and flushes serialized entries to registered ITelemetryConsumers.
/// Owned by EventBusNode, which ticks it every frame.
/// </summary>
public class TelemetrySystem
{

    private readonly List<ITelemetryConsumer> _consumers;

    private int _tick = 0;
    private double _time = 0;

    private TelemetryState State = new TelemetryState();
    
    public TelemetrySystem(List<ITelemetryConsumer> consumers)
    {
        _consumers = consumers;
    }

    public void Initialize(IEventBus eventBus)
    {
        foreach (var consumer in _consumers)
            State.Consumers.Add(consumer);

        eventBus.EventPublished += OnEventPublished;
    }

    public void Tick(double delta)
    {
        _tick++;
        _time += delta;
        
        if (!State.Enabled || State.Buffer.Count == 0)
            return;

        State.TicksSinceFlush++;
        if (State.TicksSinceFlush < State.FlushIntervalTicks)
            return;

        foreach (var consumer in State.Consumers)
            consumer.OnEntries(State.Buffer);

        State.Buffer.Clear();
        State.TicksSinceFlush = 0;
    }

    /// <summary>
    /// Flush any remaining buffered entries and dispose all consumers.
    /// Call once when the session ends.
    /// </summary>
    public void Shutdown()
    {
        if (State.Buffer.Count > 0)
        {
            foreach (var consumer in State.Consumers)
                consumer.OnEntries(State.Buffer);
            State.Buffer.Clear();
        }

        foreach (var consumer in State.Consumers)
            consumer.Dispose();
        State.Consumers.Clear();
    }

    private void OnEventPublished(DomainEventDto dto)
    {
        if (!State.Enabled) return;
        var evt = dto.Value;

        State.Buffer.Add(new TelemetryEntry(
            Tick: _tick,
            Time: _time,
            EventType: evt.GetType().Name,
            Payload: evt.ToJson(GodotTelemetryValueFormatter.Instance)
        ));
    }
}
