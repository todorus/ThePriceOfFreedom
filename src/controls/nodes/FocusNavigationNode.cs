#nullable enable

using Godot;

namespace InteractiveFiction.Controls.Nodes;

/// <summary>
/// Moves the focus between buttons and sliders with the <c>Up</c> and <c>Down</c> actions: the arrow keys, W and S, the
/// left stick and the D-pad, and moves a focused slider a step with <c>Left</c> and <c>Right</c>. It is the
/// <c>FocusNavigation</c> autoload, so every menu and dialog gets it without wiring. Pressing the focused button stays
/// Godot's own: <c>ui_accept</c> (Enter, Space, controller A).
/// </summary>
/// <remarks>
/// Each push moves one step, to the neighbour Godot's own arrow-key navigation would pick, so focus neighbours set
/// in a scene are respected; at the end of a list the focus stays. Godot's navigation reads every stick motion event
/// as a new press, so a push of the stick would skip several buttons: this node reads the actions once per frame
/// instead, and marks their events handled while it navigates, so Godot does not move the focus a second time.
/// <para>
/// A focused slider moves one <see cref="Godot.Range.Step"/> per push of <c>Left</c> or <c>Right</c>, read the same way,
/// so a push of the stick is one step too.
/// </para>
/// <para>
/// It navigates only while a button or a slider has the focus, so a text field keeps its keys and the actions reach the
/// rest of the game (the bike, the map) untouched whenever no button is in use. If the focus was lost, for example to a
/// mouse click beside the menu, the first push gives it back to the button that last had it, as long as that button
/// is still shown.
/// </para>
/// </remarks>
public partial class FocusNavigationNode : Node
{
    private static readonly StringName Up = "Up";
    private static readonly StringName Down = "Down";
    private static readonly StringName Left = "Left";
    private static readonly StringName Right = "Right";

    /// <summary>The share of a slider's range one push moves it when the slider has no step of its own.</summary>
    private const double DefaultStepShare = 0.05;

    private Viewport? _viewport;
    private Control? _last;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        _viewport = GetViewport();
        _viewport.GuiFocusChanged += OnFocusChanged;
    }

    public override void _ExitTree()
    {
        if (_viewport is { } viewport && IsInstanceValid(viewport))
            viewport.GuiFocusChanged -= OnFocusChanged;
        _viewport = null;
    }

    private void OnFocusChanged(Control control) => _last = control;

    public override void _Input(InputEvent @event)
    {
        if ((@event.IsAction(Up) || @event.IsAction(Down)) && Target() is not null)
            GetViewport().SetInputAsHandled();
        else if ((@event.IsAction(Left) || @event.IsAction(Right)) && GetViewport().GuiGetFocusOwner() is Slider)
            GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        Slide();

        var up = Input.IsActionJustPressed(Up);
        var down = Input.IsActionJustPressed(Down);
        if (up == down || Target() is not { } target)
            return;

        if (GetViewport().GuiGetFocusOwner() != target)
        {
            target.GrabFocus();
            return;
        }

        target.FindValidFocusNeighbor(up ? Side.Top : Side.Bottom)?.GrabFocus();
    }

    /// <summary>Moves the focused slider a step, if <c>Left</c> or <c>Right</c> was just pushed.</summary>
    private void Slide()
    {
        var left = Input.IsActionJustPressed(Left);
        var right = Input.IsActionJustPressed(Right);
        if (left == right || GetViewport().GuiGetFocusOwner() is not Slider slider || !slider.Editable)
            return;

        var step = slider.Step > 0 ? slider.Step : (slider.MaxValue - slider.MinValue) * DefaultStepShare;
        slider.Value += right ? step : -step;
    }

    /// <summary>
    /// The control to navigate from: the button or slider with the focus, else the last one that had it, if still shown.
    /// </summary>
    private Control? Target()
    {
        var owner = GetViewport().GuiGetFocusOwner();
        if (owner is not null)
            return Navigable(owner) ? owner : null;

        return _last is { } last && IsInstanceValid(last) && Navigable(last) && last.IsInsideTree() &&
               last.IsVisibleInTree() && last.FocusMode != Control.FocusModeEnum.None
            ? last
            : null;
    }

    private static bool Navigable(Control control) => control is BaseButton or Slider;
}
