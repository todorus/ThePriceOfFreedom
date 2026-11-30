using System;

namespace BlipsAndBlops.EventBus.Model;

public interface IEventBus
{
    public event Action<DomainEventDto> EventPublished;
}