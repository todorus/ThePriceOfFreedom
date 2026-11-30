#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using BlipsAndBlops.EventBus.Model;
using Godot;
using InteractiveFiction.Audio.Nodes;
using InteractiveFiction.Options.Authoring;
using InteractiveFiction.Options.Events;
using InteractiveFiction.Options.Models;
using InteractiveFiction.Options.Nodes;

/// <summary>
/// Checks the game's options: the <c>GameOptions</c> autoload, its answers on the bus, and the options file it saves
/// and reads, with the real <see cref="GameOptionsResource"/> and Godot's <see cref="ConfigFile"/>.
/// </summary>
public partial class OptionsVerificationNode : Node
{
    private const string Path = "user://options-verification.cfg";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override void _Ready()
    {
        try
        {
            CheckAutoload();
            CheckOwner();
            CheckFile();
            CheckAudio();
            GD.Print("OPTIONS VERIFICATION PASSED: the GameOptions autoload holds the defaults; it publishes the options on setup and on request; a change is clamped, saved, answered once with its id and read back by a new owner; a change it cannot save is rejected once and changes nothing; the options file is read by category and name, ignoring values of the wrong type; the bus layout has the music, voice and engine buses, and the AudioVolumes autoload sets their volumes from the options.");
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private void CheckAutoload()
    {
        var autoload = GetTree().Root.GetNodeOrNull<GameOptionsNode>("GameOptions");
        Check(autoload is not null, "the GameOptions autoload is in the tree");
        Check(autoload!.Defaults is not null, "the autoload has its defaults");
        var defaults = autoload.Defaults!.ToGameOptions();
        Check(defaults == GameOptions.Default, $"the default options are the model's defaults, found {defaults}");
        if (!FileAccess.FileExists(autoload.SavePath))
            Check(autoload.Current == defaults, $"without an options file the autoload plays with the defaults, found {autoload.Current}");
    }

    private (GameOptionsNode Node, List<IDomainEvent> Published) Owner(string path)
    {
        var node = new GameOptionsNode
        {
            Defaults = GD.Load<GameOptionsResource>("res://content/options/game_options.tres"),
            SavePath = path,
        };
        var published = new List<IDomainEvent>();
        node.EmitDomainEvent += dto => published.Add(dto.Value);
        AddChild(node);
        return (node, published);
    }

    private void CheckOwner()
    {
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));

        var (owner, published) = Owner(Path);
        owner.OnBusSetup();
        Check(published.SequenceEqual([new GameOptionsChangedEvent(GameOptions.Default)]),
            $"the owner publishes the defaults on setup, published: {string.Join(", ", published)}");

        owner.OnDomainEvent(new DomainEventDto { Value = new GameOptionsRequestedEvent() });
        Check(published.Count == 2 && published[1].Equals(new GameOptionsChangedEvent(GameOptions.Default)),
            $"the owner answers a request, published: {string.Join(", ", published)}");

        published.Clear();
        var wanted = new GameOptions(new TextOptions(200f, 100f)) { Audio = new AudioOptions(0.25f, 1.5f, 0f) };
        owner.OnDomainEvent(new DomainEventDto { Value = new GameOptionsChangeRequestedEvent("change-1", wanted) });
        var clamped = new GameOptions(new TextOptions(200f, 200f)) { Audio = new AudioOptions(0.25f, 1f, 0f) };
        Check(published.SequenceEqual([new GameOptionsChangedEvent(clamped, "change-1")]),
            $"a change is clamped and answered once with its id, published: {string.Join(", ", published)}");
        Check(owner.Current == clamped, $"the owner plays with the change, found {owner.Current}");
        Check(FileAccess.FileExists(Path), "the change is saved");

        var (reader, _) = Owner(Path);
        Check(reader.Current == clamped, $"a new owner reads the saved options, found {reader.Current}");

        published.Clear();
        var (unsaved, rejected) = Owner("user://no-such-folder/nested/options.cfg");
        unsaved.OnDomainEvent(new DomainEventDto { Value = new GameOptionsChangeRequestedEvent("change-2", wanted) });
        Check(rejected.Count == 1 && rejected[0] is GameOptionsChangeRejectedEvent { RequestId: "change-2" },
            $"a change that cannot be saved is rejected once, published: {string.Join(", ", rejected)}");
        Check(unsaved.Current == GameOptions.Default, $"a rejected change changes nothing, found {unsaved.Current}");

        owner.QueueFree();
        reader.QueueFree();
        unsaved.QueueFree();
    }

    private static void CheckFile()
    {
        var file = new ConfigFile();
        GameOptionsResource.FromGameOptions(new GameOptions(new TextOptions(150f, 600f)) { Audio = new AudioOptions(0.5f, 0.75f, 0.25f) }).SaveTo(file);
        Check(file.GetSections().SequenceEqual(["text", "audio"]), $"options are saved by category, sections: {string.Join(", ", file.GetSections())}");
        Check(file.GetValue("text", "RevealSpeed").AsSingle() == 150f && file.GetValue("text", "FastForwardSpeed").AsSingle() == 600f,
            "each option is saved under its name");
        Check(file.GetValue("audio", "MusicVolume").AsSingle() == 0.5f && file.GetValue("audio", "VoiceVolume").AsSingle() == 0.75f &&
              file.GetValue("audio", "EngineVolume").AsSingle() == 0.25f,
            "each volume is saved under its name, in the audio category");

        var textOnly = new ConfigFile();
        textOnly.SetValue("text", "RevealSpeed", 100f);
        var older = new GameOptionsResource();
        older.LoadFrom(textOnly);
        Check(older.ToGameOptions().Audio == AudioOptions.Default,
            $"a file written before the volumes existed keeps their defaults, found {older.ToGameOptions().Audio}");

        var mixed = new ConfigFile();
        mixed.SetValue("text", "RevealSpeed", 120);
        mixed.SetValue("text", "FastForwardSpeed", "fast");
        mixed.SetValue("text", "Unknown", 3);
        var resource = new GameOptionsResource();
        resource.LoadFrom(mixed);
        Check(resource.RevealSpeed == 120f, $"a whole number is read as a speed, found {resource.RevealSpeed}");
        Check(resource.FastForwardSpeed == TextOptions.DefaultFastForwardSpeed,
            $"a value of the wrong type keeps the option's value, found {resource.FastForwardSpeed}");
    }

    private void CheckAudio()
    {
        foreach (var bus in new[] { "Music", "Voice", "EngineTone" })
            Check(AudioServer.GetBusIndex(bus) > 0, $"the bus layout has the '{bus}' bus");

        var autoload = GetTree().Root.GetNodeOrNull<AudioVolumesNode>("AudioVolumes");
        Check(autoload is not null, "the AudioVolumes autoload is in the tree");

        var volumes = new AudioVolumesNode();
        AddChild(volumes);
        var options = GameOptions.Default with { Audio = new AudioOptions(0.5f, 0f, 0.25f) };
        volumes.OnDomainEvent(new DomainEventDto { Value = new GameOptionsChangedEvent(options) });
        var music = AudioServer.GetBusIndex("Music");
        var voice = AudioServer.GetBusIndex("Voice");
        var engine = AudioServer.GetBusIndex("EngineTone");
        Check(Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(music), 0.5f) && !AudioServer.IsBusMute(music),
            $"the music bus plays at the music volume, found {AudioServer.GetBusVolumeLinear(music)}");
        Check(AudioServer.IsBusMute(voice), "a volume of 0 mutes its bus");
        Check(Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(engine), 0.25f),
            $"the engine bus plays at the engine volume, found {AudioServer.GetBusVolumeLinear(engine)}");

        volumes.OnDomainEvent(new DomainEventDto { Value = new GameOptionsChangedEvent(GameOptions.Default) });
        Check(!AudioServer.IsBusMute(voice) && Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(voice), 1f),
            "raising a muted volume unmutes its bus");
        volumes.QueueFree();
    }
}
