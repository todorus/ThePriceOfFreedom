using Godot;

namespace BlipsAndBlops.EventBus.Model;

/// <summary>
/// Generic GodotObject wrapper that carries any IDomainEvent through a Godot signal.
/// Any node that needs to communicate intent to the domain creates one of these,
/// sets Value, emits a signal, and hands it to EventBusNode.OnDomainEvent.
/// </summary>
public partial class DomainEventDto : GodotObject
{
    public IDomainEvent Value { get; set; }
}

