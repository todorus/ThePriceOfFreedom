#nullable enable

using Godot;

namespace InteractiveFiction.Driving.Nodes;

/// <summary>An editable vehicle facing −Z, with its origin at road level.</summary>
[Tool]
[GlobalClass]
public partial class CarNode : AnimatableBody3D
{
    [ExportCategory("Bounds")]
    [Export]
    public BoxShape3D? Bounds { get; set; }

    [Signal]
    public delegate void PaintEventHandler(Color color);

    public void SetPaint(Color color) => EmitSignal(SignalName.Paint, color);
}
