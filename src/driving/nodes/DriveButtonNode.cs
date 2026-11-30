#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.Scenes.Events;
using Godot;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Models;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>
/// Pressing it opens its driving <see cref="Scene"/> for a drive of <see cref="Distance"/> with <see cref="Forks"/>
/// forks, in <see cref="Direction"/>: it publishes a
/// <see cref="SceneChangeRequestedEvent"/> whose argument is a <see cref="DriveRequestedEvent"/>.
/// </summary>
[GlobalClass]
public partial class DriveButtonNode : Button, IDomainEventPublisher
{
    /// <summary>The driving scene to open.</summary>
    [Export] public PackedScene? Scene { get; set; }

    /// <summary>How far the drive goes, from the start to the target.</summary>
    [Export(PropertyHint.Range, "100,20000,10,or_greater,suffix:m")]
    public float Distance { get; set; } = 3000f;

    /// <summary>How many times the route splits along the way.</summary>
    [Export(PropertyHint.Range, "0,20,1,or_greater")]
    public int Forks { get; set; } = 2;

    /// <summary>Which way the drive runs across the screen.</summary>
    [Export] public TravelDirection Direction { get; set; } = TravelDirection.Right;

    public event Action<DomainEventDto>? EmitDomainEvent;

    public override void _Pressed()
    {
        if (Scene is null)
        {
            GD.PushError($"{nameof(DriveButtonNode)} '{Name}' has no Scene to drive in.");
            return;
        }

        EmitDomainEvent?.Invoke(new DomainEventDto
        {
            Value = new SceneChangeRequestedEvent(Scene.ResourcePath, new DriveRequestedEvent(Distance, Forks, Direction: Direction)),
        });
    }
}
