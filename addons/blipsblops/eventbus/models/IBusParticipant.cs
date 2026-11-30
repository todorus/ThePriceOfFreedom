namespace BlipsAndBlops.EventBus.Model;

/// <summary>
/// Shared base for anything the <c>EventBusNode</c> wires up — every
/// <see cref="IDomainEventConsumer"/> and <see cref="IDomainEventPublisher"/> is one.
/// <see cref="OnBusSetup"/> is called once, by the bus, after the whole tree has been
/// registered and every node's <c>_Ready</c> has run. Publishers that need to emit an
/// initial event should do it here instead of guessing with <c>CallDeferred</c>: the bus
/// guarantees both that publishers/consumers are connected and that node state built in
/// <c>_Ready</c> exists. Defaulted to a no-op so participants only override it when needed.
/// </summary>
public interface IBusParticipant
{
    void OnBusSetup() { }
}
