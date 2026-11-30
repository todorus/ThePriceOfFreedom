#nullable enable

using System.Collections.Immutable;
using System.Linq;
using Godot;
using InteractiveFiction.Credits.Dto;

namespace InteractiveFiction.Credits.Nodes;

/// <summary>
/// Plays the sound of each pair of the credit on show, as the pair starts (<see cref="PlayPair"/>), cutting off what
/// plays. Once it has played, it raises <see cref="HeardEventHandler"/> with the credit and the pair, so the pair can
/// end. A pair without a sound plays nothing and answers nothing: nothing waits for it.
/// </summary>
/// <remarks>
/// Each answer names the credit and the pair it is for, so a late answer, for a pair that is no longer showing, is told
/// apart. In the credits screen: <c>PeopleChanged</c> → <see cref="ShowCredits"/>, the roll's <c>PairStarted</c> →
/// <see cref="PlayPair"/>, <see cref="HeardEventHandler"/> → the roll's <c>OnHeard</c>, and <c>Closing</c> →
/// <see cref="Silence"/>.
/// </remarks>
[GlobalClass]
public partial class CreditVoiceNode : AudioStreamPlayer
{
    /// <summary>The sound of <paramref name="pair"/> of <paramref name="credit"/> (both counting from 0) has played.</summary>
    [Signal] public delegate void HeardEventHandler(int credit, int pair);

    private ImmutableList<ImmutableList<AudioStream?>> _sounds = [];
    private (int Credit, int Pair)? _playing;

    public override void _Ready() => Finished += OnFinished;

    /// <summary>The people in the credits, in order, with the sound of each of their pairs.</summary>
    public void ShowCredits(CreditsDto people) =>
        _sounds = people.Value.Select(person => person.Pairs.Select(pair => pair.Sound).ToImmutableList()).ToImmutableList();

    /// <summary>Plays the sound of <paramref name="pair"/> of <paramref name="credit"/>, cutting off what plays.</summary>
    public void PlayPair(int credit, int pair)
    {
        Silence();
        var sound = credit >= 0 && credit < _sounds.Count && pair >= 0 && pair < _sounds[credit].Count
            ? _sounds[credit][pair]
            : null;
        if (sound is null)
            return;
        _playing = (credit, pair);
        Stream = sound;
        Play();
    }

    /// <summary>Stops the sound playing, without an answer.</summary>
    public void Silence()
    {
        _playing = null;
        Stop();
    }

    private void OnFinished()
    {
        if (_playing is not { } playing)
            return;
        _playing = null;
        EmitSignal(SignalName.Heard, playing.Credit, playing.Pair);
    }
}
