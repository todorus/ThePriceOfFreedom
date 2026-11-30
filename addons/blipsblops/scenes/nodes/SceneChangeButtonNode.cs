#nullable enable
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using System;

namespace BlipsAndBlops.Scenes.Nodes;

/// <summary>Pressing it publishes a <see cref="SceneChangeRequestedEvent"/> for its <see cref="Scene"/>.</summary>
public partial class SceneChangeButtonNode : Button, IDomainEventPublisher
{
    [Export] public PackedScene? Scene { get; set; }

    public event Action<DomainEventDto>? EmitDomainEvent;

    public override void _Pressed()
    {
        if (Scene is null)
        {
            GD.PushError($"{nameof(SceneChangeButtonNode)} '{Name}' has no Scene to switch to.");
            return;
        }

        EmitDomainEvent?.Invoke(new DomainEventDto { Value = new SceneChangeRequestedEvent(Scene.ResourcePath) });
    }
}
