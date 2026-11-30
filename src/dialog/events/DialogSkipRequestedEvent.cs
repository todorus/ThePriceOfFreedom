using BlipsAndBlops.EventBus.Model;

namespace InteractiveFiction.Dialog.Events;

/// <summary>
/// A tester pressed the debug skip in the dialog (debug builds only): it shows everything at once and picks the first of
/// every choice until the story offers options on the map or ends. Published so telemetry shows that a session
/// skipped; its place among the story's events shows where. Nothing needs to answer it.
/// </summary>
public sealed record DialogSkipRequestedEvent : IDomainEvent;
