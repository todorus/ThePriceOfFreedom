using System;

namespace BlipsAndBlops.EventBus.Model;

public interface IDomainEventPublisher : IBusParticipant
{
    public event Action<DomainEventDto> EmitDomainEvent;
}