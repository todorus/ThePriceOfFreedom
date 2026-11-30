#nullable enable

using Godot;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Dialog.Dto;

/// <summary>Carries a <see cref="DialogLine"/> from the dialog's presenter to its column, through a signal.</summary>
/// <remarks>Reference counted, so the line is freed once neither side holds it.</remarks>
public partial class DialogLineDto : RefCounted
{
    public DialogLine Value { get; set; } = new(null, []);
}
