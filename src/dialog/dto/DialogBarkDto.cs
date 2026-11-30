#nullable enable

using Godot;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Dialog.Dto;

/// <summary>
/// Carries a <see cref="BarkReading"/> from the dialog's presenter to its bark player, through a signal: who barks,
/// which bark and which variation, which may be none, so a random one plays.
/// </summary>
/// <remarks>Reference counted, so the reading is freed once neither side holds it.</remarks>
public partial class DialogBarkDto : RefCounted
{
    public BarkReading Value { get; set; } = new(null, null, null, []);
}
