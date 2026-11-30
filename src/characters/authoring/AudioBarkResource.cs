#nullable enable

using System;
using System.Linq;
using Godot;
using Godot.Collections;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Characters.Authoring;

/// <summary>
/// One of a character's barks: a short voice line a story plays with a line the character speaks, by writing
/// <c>#bark: &lt;id&gt;</c> on it. It holds the bark's variations, such as three recordings of <c>bye</c>: a story
/// picks one (<c>#bark: bye-2</c>, counting from 1) or gets a random one (<c>#bark: bye</c>). Authored in a
/// character's <see cref="CharacterResource.Barks"/>; one bark can be shared by several characters. Presentation data
/// only; never copied into the domain character.
/// </summary>
[Tool]
[GlobalClass]
public partial class AudioBarkResource : Resource
{
    private string _id = "";
    private Array<AudioStream> _clips = new();

    /// <summary>
    /// The name writers give the bark in a story's <c>#bark:</c> tag, e.g. <c>bye</c>. Only unique per character: several
    /// characters can each have a <c>bye</c>. Matched without regard to capitalisation. Do not end it in <c>-</c> and a
    /// number: that reads as a variation.
    /// </summary>
    [ExportCategory("Bark")]
    [Export]
    public string Id
    {
        get => _id;
        set
        {
            if (_id == value)
                return;
            _id = value;
            EmitChanged();
        }
    }

    /// <summary>
    /// The variations, in order: the first is <c>&lt;id&gt;-1</c>, e.g. <c>content/characters/_general/Bye 1.wav</c>.
    /// Empty entries are skipped.
    /// </summary>
    [Export]
    public Array<AudioStream> Clips
    {
        get => _clips;
        set
        {
            _clips = value ?? new();
            EmitChanged();
        }
    }

    /// <summary>
    /// The clip of a variation (see <see cref="BarkVariations.Pick"/>): the one asked for, counting from 1, and the
    /// nearest one there is when it is out of range; a random one when <paramref name="variation"/> is <c>null</c>.
    /// <c>null</c> when the bark has no clips.
    /// </summary>
    public AudioStream? Clip(int? variation, Random random)
    {
        var clips = Clips.Where(clip => clip is not null).ToArray();
        return clips.Length == 0 ? null : clips[BarkVariations.Pick(clips.Length, variation, random)];
    }
}
