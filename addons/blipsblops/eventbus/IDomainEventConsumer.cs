namespace BlipsAndBlops.EventBus.Model;

/// <summary>
/// Implemented by nodes that want to receive domain events but should not be
/// wired to the <see cref="EventBusNode"/> by hand in every scene.
/// This deliberately breaks the "no node searching" architecture rule to avoid
/// the maintenance burden of hooking up every NPC in the editor.
/// </summary>
public interface IDomainEventConsumer : IBusParticipant
{
    void OnDomainEvent(DomainEventDto dto);
}
