#nullable enable

using System;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Options.Authoring;
using InteractiveFiction.Options.Events;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Options.Nodes;

/// <summary>
/// The owner of the game's options at runtime. It is the <c>GameOptions</c> autoload (<c>scenes/game_options.tscn</c>),
/// so it outlives every scene, and the event bus finds it like any other participant.
/// </summary>
/// <remarks>
/// <para>
/// On ready it starts from <see cref="Defaults"/> and reads over them whatever the player's options file
/// (<see cref="SavePath"/>) holds, then keeps only the <see cref="GameOptions"/> built from them. Once the bus is set up
/// it publishes them as a <see cref="GameOptionsChangedEvent"/>, and it answers every
/// <see cref="GameOptionsRequestedEvent"/> with the same.
/// </para>
/// <para>
/// A <see cref="GameOptionsChangeRequestedEvent"/> is answered with exactly one <see cref="GameOptionsChangedEvent"/>
/// carrying its id, once the options are saved, or one <see cref="GameOptionsChangeRejectedEvent"/> if the file could
/// not be written; the options then stay as they were. The file is a <see cref="ConfigFile"/>, one section per category
/// of <see cref="GameOptionsResource"/>, so it holds values only, never a script.
/// </para>
/// </remarks>
public partial class GameOptionsNode : Node, IDomainEventConsumer, IDomainEventPublisher
{
    /// <summary>The options a game starts with: <c>res://content/options/game_options.tres</c>.</summary>
    [Export]
    public GameOptionsResource? Defaults { get; set; }

    /// <summary>Where the player's options are kept.</summary>
    [Export]
    public string SavePath { get; set; } = "user://options.cfg";

    private GameOptions _options = GameOptions.Default;

    public event Action<DomainEventDto>? EmitDomainEvent;

    /// <summary>The options the game plays with now.</summary>
    public GameOptions Current => _options;

    public override void _Ready()
    {
        var resource = Defaults?.Duplicate() as GameOptionsResource ?? new GameOptionsResource();
        var file = new ConfigFile();
        var error = file.Load(SavePath);
        if (error == Error.Ok)
            resource.LoadFrom(file);
        else if (error != Error.FileNotFound)
            GD.PushWarning($"{nameof(GameOptionsNode)}: the options file '{SavePath}' could not be read ({error}); the defaults are used.");
        _options = resource.ToGameOptions();
    }

    public void OnBusSetup() => Publish(new GameOptionsChangedEvent(_options));

    public void OnDomainEvent(DomainEventDto dto)
    {
        switch (dto.Value)
        {
            case GameOptionsRequestedEvent:
                Publish(new GameOptionsChangedEvent(_options));
                break;
            case GameOptionsChangeRequestedEvent change:
                Change(change);
                break;
        }
    }

    private void Change(GameOptionsChangeRequestedEvent change)
    {
        var options = change.Options.Clamped();
        var file = new ConfigFile();
        GameOptionsResource.FromGameOptions(options).SaveTo(file);
        var error = file.Save(SavePath);
        if (error != Error.Ok)
        {
            Publish(new GameOptionsChangeRejectedEvent(change.RequestId, $"the options file '{SavePath}' could not be written ({error})"));
            return;
        }

        _options = options;
        Publish(new GameOptionsChangedEvent(_options, change.RequestId));
    }

    private void Publish(IDomainEvent domainEvent) =>
        EmitDomainEvent?.Invoke(new DomainEventDto { Value = domainEvent });
}
