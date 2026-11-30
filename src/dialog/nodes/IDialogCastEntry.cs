#nullable enable

using System;
using Godot;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// What <see cref="DialogCastNode"/> hands each character it shows. The root of its <c>Entry</c> scene implements it
/// and decides how the character looks: how their sprite fills the slot the cast gives it, where it is aligned in it,
/// and how they fade in, out and between speaking and listening.
/// </summary>
public interface IDialogCastEntry
{
    /// <summary>The character's full sprite.</summary>
    void ShowCharacter(Texture2D full);

    /// <summary>The character joins, or comes back while leaving: they appear, speaking or listening.</summary>
    void Enter(bool speaking);

    /// <summary>The character speaks (or the line is narration), or listens while another speaks.</summary>
    void ShowSpeaking(bool speaking);

    /// <summary>
    /// The character leaves: once they are gone, call <paramref name="left"/>, unless <see cref="Enter"/> brought them
    /// back first, in which case it is never called.
    /// </summary>
    void Leave(Action left);
}
