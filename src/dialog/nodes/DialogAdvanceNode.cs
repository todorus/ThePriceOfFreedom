#nullable enable

using Godot;
using InteractiveFiction.Dialog.Models;

namespace InteractiveFiction.Dialog.Nodes;

/// <summary>
/// The player's advance through the dialog: <c>ui_accept</c> (Enter, Space, the controller's A) or a left click. A tap
/// hurries what is being shown (<see cref="HurriedEventHandler"/>); held for <see cref="HoldDelay"/> it fast-forwards
/// until let go (<see cref="FastForwardChangedEventHandler"/>). <see cref="AdvancePress"/> tells the two apart.
/// </summary>
/// <remarks>
/// <para>
/// It reads input only while the dialog is in use (<see cref="SetActive"/>), so the map's clicks and keys are left alone,
/// and only input nothing else took: a focused choice button takes <c>ui_accept</c> first, so it is pressed as before.
/// A click on the dialog panel reaches it through <see cref="OnGuiInput"/>. The press is one press whatever gives it,
/// and it ends once nothing that gives it is held any more, even if the release was taken by something else.
/// </para>
/// <para>Connect <c>Presenter.ActiveChanged</c> to <see cref="SetActive"/>, the dialog panel's <c>gui_input</c> to
/// <see cref="OnGuiInput"/>, <see cref="HurriedEventHandler"/> to the column's <c>Hurry</c> and
/// <see cref="FastForwardChangedEventHandler"/> to its <c>SetFastForward</c>. Every connection may be deferred.</para>
/// </remarks>
public partial class DialogAdvanceNode : Node
{
    /// <summary>The player tapped the advance: finish what is being shown.</summary>
    [Signal] public delegate void HurriedEventHandler();

    /// <summary>The player holds the advance, or let it go: fast-forward while <paramref name="held"/>.</summary>
    [Signal] public delegate void FastForwardChangedEventHandler(bool held);

    /// <summary>How long the advance is held before it fast-forwards, in seconds.</summary>
    [Export] public double HoldDelay { get; set; } = AdvancePress.DefaultHoldDelay;

    private static readonly StringName Accept = "ui_accept";

    private AdvancePress _press = AdvancePress.Released;
    private bool _active;

    /// <summary>Whether the dialog is in use. Letting it go out of use ends a hold. Connect <c>Presenter.ActiveChanged</c> here.</summary>
    public void SetActive(bool active)
    {
        _active = active;
        if (!active)
            Apply(_press.Release());
    }

    /// <summary>Input on the dialog panel. Connect the panel's <c>gui_input</c> here.</summary>
    public void OnGuiInput(InputEvent @event)
    {
        if (_active && @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            Apply(_press.Press(Now));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_active || @event.IsEcho())
            return;

        if (@event.IsActionPressed(Accept) || @event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            Apply(_press.Press(Now));
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        if (_press.PressedAt is null)
            return;

        if (!Input.IsActionPressed(Accept) && !Input.IsMouseButtonPressed(MouseButton.Left))
            Apply(_press.Release());
        else
            Apply(_press.Tick(Now));
    }

    private static double Now => Godot.Time.GetTicksUsec() / 1_000_000.0;

    private void Apply((AdvancePress Press, AdvanceSignal Signal) change)
    {
        _press = change.Press with { HoldDelay = HoldDelay };
        switch (change.Signal)
        {
            case AdvanceSignal.Hurry:
                EmitSignal(SignalName.Hurried);
                break;
            case AdvanceSignal.FastForwardStarted:
                EmitSignal(SignalName.FastForwardChanged, true);
                break;
            case AdvanceSignal.FastForwardStopped:
                EmitSignal(SignalName.FastForwardChanged, false);
                break;
        }
    }
}
