#nullable enable

using System;
using Godot;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// A map option as a row of the list beside the map, an entry of <see cref="MapOptionsNode"/>: an icon and the
/// option's description on a panel. While the option is selected (<see cref="MapOptionLook.Hover"/>) it shows
/// <see cref="HoverIcon"/> on <see cref="HoverStyle"/>; otherwise <see cref="ActiveIcon"/> on <see cref="ActiveStyle"/>.
/// </summary>
/// <remarks>
/// The list shows the same option pointed at as the map, whether the keys or the mouse point at it. The mouse
/// entering, leaving and pressing the row are told with the option's index (<see cref="IMapOptionInput"/>), as on the
/// map's icons, but the row shows no tooltip: its description is already on it. Like the icons, it never takes the
/// GUI's focus, and a press is told once the row is done handling it, as pressing it removes it. Its children should
/// ignore the mouse, so the row gets it. It raises what to show for its children:
/// connect <see cref="IconChangedEventHandler"/> to a <see cref="TextureRect"/>'s <c>set_texture</c> and
/// <see cref="DescriptionChangedEventHandler"/> to a <see cref="Label"/>'s <c>set_text</c>, and
/// <see cref="TextColorChangedEventHandler"/> to its <c>set_self_modulate</c>. The panel's style it sets on itself.
/// </remarks>
[GlobalClass]
public partial class MapOptionRowNode : PanelContainer, IMapOptionEntry, IMapOptionInput
{
    /// <summary>The icon to show.</summary>
    [Signal] public delegate void IconChangedEventHandler(Texture2D icon);

    /// <summary>The option's description.</summary>
    [Signal] public delegate void DescriptionChangedEventHandler(string description);

    /// <summary>The colour of the description: <see cref="HoverTextColor"/> while selected, else <see cref="ActiveTextColor"/>.</summary>
    [Signal] public delegate void TextColorChangedEventHandler(Color color);

    private static readonly StringName Panel = "panel";

    [ExportCategory("Look")]
    [Export] public Texture2D? ActiveIcon { get; set; }

    [Export] public Texture2D? HoverIcon { get; set; }

    [Export] public StyleBox? ActiveStyle { get; set; }

    [Export] public StyleBox? HoverStyle { get; set; }

    [Export] public Color ActiveTextColor { get; set; } = new(0.71f, 0.78f, 0.89f);

    [Export] public Color HoverTextColor { get; set; } = new(0.99f, 0.46f, 0.84f);

    private int _index = -1;
    private string _description = "";
    private MapOptionLook _look = MapOptionLook.Active;

    public event Action<int>? OptionHovered;
    public event Action<int>? OptionUnhovered;
    public event Action<int>? OptionPressed;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        MouseEntered += () => OptionHovered?.Invoke(_index);
        MouseExited += () => OptionUnhovered?.Invoke(_index);
        Show(_description, _look);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
            return;
        AcceptEvent();
        var index = _index;
        Callable.From(() => OptionPressed?.Invoke(index)).CallDeferred();
    }

    public void ShowOption(int index, string description, MapOptionLook look)
    {
        _index = index;
        _description = description;
        _look = look;
        if (IsNodeReady())
            Show(description, look);
    }

    private void Show(string description, MapOptionLook look)
    {
        var hover = look == MapOptionLook.Hover;
        if ((hover ? HoverStyle : ActiveStyle) is { } style)
            AddThemeStyleboxOverride(Panel, style);
        if ((hover ? HoverIcon : ActiveIcon) is { } icon)
            EmitSignal(SignalName.IconChanged, icon);
        EmitSignal(SignalName.DescriptionChanged, description);
        EmitSignal(SignalName.TextColorChanged, hover ? HoverTextColor : ActiveTextColor);
    }
}
