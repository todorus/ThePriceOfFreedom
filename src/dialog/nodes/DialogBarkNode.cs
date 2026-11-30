#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using InteractiveFiction.Characters.Authoring;
using InteractiveFiction.Dialog.Dto;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// Plays the dialog's barks: the short voice line a line's speaker registers under the id of the line's
/// <c>#bark:</c> tag (<see cref="CharacterResource.Barks"/>), in the variation the tag names or a random one
/// (<see cref="AudioBarkResource.Clip"/>). A new bark cuts off the one playing, and a new dialogue silences it.
/// </summary>
/// <remarks>
/// Each request names the character and the bark, so it does not matter in which order, or how late, requests and
/// <see cref="OnDialogueStarted"/> arrive: the last one wins. A character or bark the registry does not have plays
/// nothing and warns once, so a typo in a story or a clip not yet recorded shows up in the log.
/// </remarks>
public partial class DialogBarkNode : AudioStreamPlayer
{
    /// <summary>Where each character's barks are found, by the character's id.</summary>
    [Export] public CharacterRegistryResource? CharacterRegistry { get; set; }

    /// <summary>
    /// Seeds the random pick of a variation when a story names none, so a run can be repeated; 0 seeds it afresh each
    /// run.
    /// </summary>
    [Export] public int Seed { get; set; }

    private readonly HashSet<string> _warned = [];
    private Random? _random;

    /// <summary>Plays the speaker's bark. Connect the presenter's <c>BarkRequested</c> here.</summary>
    public void OnBarkRequested(int turn, DialogBarkDto bark)
    {
        if (bark.Value is not { Speaker: { } speaker, Bark: { } id } reading)
            return;
        _random ??= Seed == 0 ? new Random() : new Random(Seed);
        if (Clip(speaker.Value, id, reading.Variation, _random) is not { } clip)
            return;

        Stream = clip;
        Play();
    }

    /// <summary>Silences the bark playing, if any. Connect the presenter's <c>DialogueStarted</c> here.</summary>
    public void OnDialogueStarted() => Stop();

    private AudioStream? Clip(string speaker, string bark, int? variation, Random random)
    {
        if (CharacterRegistry is null)
        {
            Warn("", $"{nameof(DialogBarkNode)} '{Name}' has no {nameof(CharacterRegistry)}, so it plays no barks.");
            return null;
        }

        if (CharacterRegistry.GetCharacter(speaker) is not { } character)
        {
            Warn(speaker, $"{nameof(DialogBarkNode)} '{Name}': the character '{speaker}' is not in the registry, so their bark '{bark}' does not play.");
            return null;
        }

        if (character.GetBark(bark) is not { } found)
        {
            Warn($"{speaker}/{bark}", $"{nameof(DialogBarkNode)} '{Name}': the character '{speaker}' has no bark '{bark}', so it does not play.");
            return null;
        }

        var clip = found.Clip(variation, random);
        if (clip is null)
            Warn($"{speaker}/{bark}", $"{nameof(DialogBarkNode)} '{Name}': the bark '{bark}' of '{speaker}' has no clips, so it does not play.");
        return clip;
    }

    /// <summary>Warns once per key, so a missing bark does not warn on every line.</summary>
    private void Warn(string key, string message)
    {
        if (_warned.Add(key))
            GD.PushWarning(message);
    }
}
