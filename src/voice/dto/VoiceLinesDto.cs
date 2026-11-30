#nullable enable

using Godot;
using InteractiveFiction.Voice.Models;

namespace InteractiveFiction.Voice.Dto;

/// <summary>
/// Carries what the Voice Lines plugin read from the story and the characters to its screen, through a signal: the
/// voice actors' script, the integration report built from it, and everything the principals say.
/// </summary>
/// <remarks>Reference counted, so it is freed once neither side holds it.</remarks>
public partial class VoiceLinesDto : RefCounted
{
    /// <summary>Every barked line, per role.</summary>
    public VoiceScript Script { get; set; } = new([], []);

    /// <summary>Every character's barks, checked against the script.</summary>
    public BarkIntegrationReport Report { get; set; } = new([]);

    /// <summary>Every line the principal characters say, barked or not, per role.</summary>
    public DialogueScript Dialogue { get; set; } = new([], [], []);
}
