#nullable enable

using Godot;
using InteractiveFiction.Options.Models;

namespace InteractiveFiction.Options.Authoring;

/// <summary>
/// The options the player chooses for the whole game, authored as a <c>.tres</c> for their defaults
/// (<c>content/options/game_options.tres</c>). It is also what the player's choices are kept in: the
/// <c>GameOptions</c> autoload writes it to, and reads it from, the player's options file with
/// <see cref="SaveTo"/> and <see cref="LoadFrom"/>.
/// </summary>
/// <remarks>
/// Each category is a group of options, built into its own record by <see cref="ToGameOptions"/> (<c>Text</c> into
/// <see cref="TextOptions"/>, <c>Audio</c> into <see cref="AudioOptions"/>). A new option is an <c>[Export]</c> in its category, set in
/// <see cref="ToGameOptions"/> and <see cref="FromGameOptions"/>; the options file picks it up by itself.
/// </remarks>
[Tool]
[GlobalClass]
public partial class GameOptionsResource : Resource
{
    /// <summary>The section of the options file for options exported before any category.</summary>
    public const string UncategorisedSection = "options";

    private float _revealSpeed = TextOptions.DefaultRevealSpeed;
    private float _fastForwardSpeed = TextOptions.DefaultFastForwardSpeed;
    private float _musicVolume = AudioOptions.DefaultMusicVolume;
    private float _voiceVolume = AudioOptions.DefaultVolume;
    private float _engineVolume = AudioOptions.DefaultVolume;

    /// <summary>How fast a paragraph is revealed as the player reads, in pixels per second of the sweep.</summary>
    [ExportCategory("Text")]
    [Export(PropertyHint.Range, "10,5000,1,suffix:px/s")]
    public float RevealSpeed
    {
        get => _revealSpeed;
        set
        {
            if (_revealSpeed == value)
                return;
            _revealSpeed = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// How fast a paragraph is revealed while the player holds the advance, in pixels per second of the sweep. Never
    /// slower than <see cref="RevealSpeed"/> in the game.
    /// </summary>
    [Export(PropertyHint.Range, "10,5000,1,suffix:px/s")]
    public float FastForwardSpeed
    {
        get => _fastForwardSpeed;
        set
        {
            if (_fastForwardSpeed == value)
                return;
            _fastForwardSpeed = value;
            EmitChanged();
        }
    }

    /// <summary>How loud the music plays, from 0 (silent) to 1 (as mixed).</summary>
    [ExportCategory("Audio")]
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float MusicVolume
    {
        get => _musicVolume;
        set
        {
            if (_musicVolume == value)
                return;
            _musicVolume = value;
            EmitChanged();
        }
    }

    /// <summary>How loud the characters' voices play, from 0 (silent) to 1 (as mixed).</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float VoiceVolume
    {
        get => _voiceVolume;
        set
        {
            if (_voiceVolume == value)
                return;
            _voiceVolume = value;
            EmitChanged();
        }
    }

    /// <summary>How loud the bike's engine plays, from 0 (silent) to 1 (as mixed).</summary>
    [Export(PropertyHint.Range, "0,1,0.01")]
    public float EngineVolume
    {
        get => _engineVolume;
        set
        {
            if (_engineVolume == value)
                return;
            _engineVolume = value;
            EmitChanged();
        }
    }

    /// <summary>The options, brought within their bounds.</summary>
    public GameOptions ToGameOptions() => new GameOptions(new TextOptions(RevealSpeed, FastForwardSpeed))
    {
        Audio = new AudioOptions(MusicVolume, VoiceVolume, EngineVolume),
    }.Clamped();

    /// <summary>A resource holding these options, such as the ones an options screen asks for, to save them.</summary>
    public static GameOptionsResource FromGameOptions(GameOptions options) => new()
    {
        RevealSpeed = options.Text.RevealSpeed,
        FastForwardSpeed = options.Text.FastForwardSpeed,
        MusicVolume = options.Audio.MusicVolume,
        VoiceVolume = options.Audio.VoiceVolume,
        EngineVolume = options.Audio.EngineVolume,
    };

    /// <summary>Writes every exported option into <paramref name="file"/>, one section per category.</summary>
    public void SaveTo(ConfigFile file)
    {
        foreach (var (section, name) in Options())
            file.SetValue(section, name, Get(name));
    }

    /// <summary>
    /// Reads every exported option <paramref name="file"/> holds, by its category and name. An option the file does
    /// not hold, or holds as another type, keeps its value, so a file written before an option existed still loads.
    /// </summary>
    public void LoadFrom(ConfigFile file)
    {
        foreach (var (section, name) in Options())
        {
            if (!file.HasSectionKey(section, name))
                continue;
            var value = file.GetValue(section, name);
            var current = Get(name);
            if (value.VariantType == current.VariantType)
                Set(name, value);
            else if (value.VariantType == Variant.Type.Int && current.VariantType == Variant.Type.Float)
                Set(name, (float)value.AsInt64());
            else
                GD.PushWarning($"{nameof(GameOptionsResource)}: the option '{section}/{name}' is a {value.VariantType}, not a {current.VariantType}; it keeps its value.");
        }
    }

    /// <summary>Every exported option of this resource, with the section of its category.</summary>
    private System.Collections.Generic.IEnumerable<(string Section, string Name)> Options()
    {
        var section = UncategorisedSection;
        foreach (var property in GetPropertyList())
        {
            var name = property["name"].AsString();
            var usage = (PropertyUsageFlags)property["usage"].AsInt64();
            if (usage.HasFlag(PropertyUsageFlags.Category))
                section = name.ToLowerInvariant();
            else if (usage.HasFlag(PropertyUsageFlags.ScriptVariable) && usage.HasFlag(PropertyUsageFlags.Storage))
                yield return (section, name);
        }
    }
}
