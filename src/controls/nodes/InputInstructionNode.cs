#nullable enable

using Godot;

namespace InteractiveFiction.Controls.Nodes;

/// <summary>
/// The root of one scheme's input instruction (<see cref="InputInstructionsNode"/>), on any <c>Control</c>. It passes
/// whether the screen is mirrored on to the parts of the instruction that change with it, such as the keys to
/// accelerate and brake on a drive to screen left, with <see cref="MirroredChangedEventHandler"/>.
/// </summary>
/// <remarks>
/// Connect the instructions' <c>MirroredChanged</c> to <see cref="OnMirroredChanged"/>, and, inside the instruction's
/// scene, <see cref="MirroredChangedEventHandler"/> to the <c>OnMirroredChanged</c> of every icon that mirrors, such as a
/// <c>MirroredTextureNode</c>. The connections may be deferred. An instruction that never mirrors needs neither.
/// </remarks>
[GlobalClass]
public partial class InputInstructionNode : Control
{
    /// <summary>Whether the screen is mirrored. Connect it to the <c>OnMirroredChanged</c> of every icon that mirrors.</summary>
    [Signal] public delegate void MirroredChangedEventHandler(bool mirrored);

    /// <summary>Whether the screen is mirrored. Connect the instructions' <c>MirroredChanged</c> here.</summary>
    public void OnMirroredChanged(bool mirrored) => EmitSignal(SignalName.MirroredChanged, mirrored);
}
