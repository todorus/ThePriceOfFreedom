#nullable enable
using System;
using System.Collections.Generic;

namespace BlipsAndBlops.EventBus.Model;

public sealed class EventBus : IEventBus
{
    private readonly Dictionary<Type, List<Delegate>> _handlers = new();

    /// <summary>
    /// Global listener invoked after every event publication, regardless of type.
    /// EventBusNode-style hosts subscribe to re-emit events outward as a Godot signal so
    /// adapter/debug nodes can react without subscribing to the bus directly.
    /// </summary>
    public event Action<DomainEventDto>? EventPublished;

    public void Subscribe<TEvent>(Action<TEvent> handler) where TEvent : IDomainEvent
    {
        var type = typeof(TEvent);
        if (!_handlers.TryGetValue(type, out var handlers))
        {
            handlers = new List<Delegate>();
            _handlers[type] = handlers;
        }

        handlers.Add(handler);
    }

    public void Unsubscribe<TEvent>(Action<TEvent> handler) where TEvent : IDomainEvent
    {
        var type = typeof(TEvent);
        if (_handlers.TryGetValue(type, out var handlers))
        {
            handlers.Remove(handler);
            if (handlers.Count == 0)
            {
                _handlers.Remove(type);
            }
        }
    }

    public void Publish<TEvent>(TEvent domainEvent) where TEvent : IDomainEvent
    {
        var type = typeof(TEvent);
        if (_handlers.TryGetValue(type, out var handlers))
        {
            // Copy to avoid modification-during-iteration issues.
            var snapshot = handlers.ToArray();
            foreach (var handler in snapshot)
                ((Action<TEvent>)handler)(domainEvent);
        }

        var dto = new DomainEventDto
        {
            Value = domainEvent
        };

        EventPublished?.Invoke(dto);
    }

    /// <summary>
    /// Dispatches an event by its runtime type. Used by a host node
    /// to forward events arriving through Godot signals as IDomainEvent references.
    /// </summary>
    public void Publish(IDomainEvent domainEvent)
    {
        var type = domainEvent.GetType();
        if (_handlers.TryGetValue(type, out var handlers))
        {
            var snapshot = handlers.ToArray();
            foreach (var handler in snapshot)
                handler.DynamicInvoke(domainEvent);
        }
        
        var dto = new DomainEventDto
        {
            Value = domainEvent
        };
        EventPublished?.Invoke(dto);
    }
}