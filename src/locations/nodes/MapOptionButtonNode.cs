#nullable enable

using System;
using Godot;
using InteractiveFiction.Locations.Models;

namespace InteractiveFiction.Locations.Nodes;

/// <summary>
/// A map option as a button over its location, an entry of <see cref="MapOptionsNode"/>. It draws nothing itself: it
/// raises the icon to show and the option's description, and the scene draws them. The icon follows the option's look:
/// <see cref="NormalIcon"/> while its location is not focused, <see cref="ActiveIcon"/> while it is but another option
/// is pointed at, and <see cref="HoverIcon"/> while it is pointed at or under the mouse.
/// </summary>
/// <remarks>
/// Put it on any button, such as a <see cref="TextureButton"/> without textures, and connect
/// <see cref="IconChangedEventHandler"/> to a child <see cref="TextureRect"/>'s <c>set_texture</c> and
/// <see cref="DescriptionChangedEventHandler"/> to its own <c>set_tooltip_text</c>. Children that draw should ignore
/// the mouse, so the button gets it.
/// <para>
/// It never takes the GUI's focus, so the keys keep stepping through the map rather than the buttons. The mouse
/// entering, leaving and pressing it are told with the option's index (<see cref="IMapOptionInput"/>); a press is told
/// once the button is done handling it, as pressing it may remove it.
/// </para>
/// </remarks>
[GlobalClass]
public partial class MapOptionButtonNode : BaseButton, IMapOptionEntry, IMapOptionInput
{
    /// <summary>The icon to show.</summary>
    [Signal] public delegate void IconChangedEventHandler(Texture2D icon);

    /// <summary>The option's description.</summary>
    [Signal] public delegate void DescriptionChangedEventHandler(string description);

    [ExportCategory("Look")]
    [Export] public Texture2D? NormalIcon { get; set; }

    [Export] public Texture2D? ActiveIcon { get; set; }

    [Export] public Texture2D? HoverIcon { get; set; }

    private int _index = -1;
    private string _description = "";
    private MapOptionLook _look = MapOptionLook.Normal;
    private bool _mouseOver;

    public event Action<int>? OptionHovered;
    public event Action<int>? OptionUnhovered;
    public event Action<int>? OptionPressed;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        MouseEntered += () =>
        {
            _mouseOver = true;
            ShowIcon();
            OptionHovered?.Invoke(_index);
        };
        MouseExited += () =>
        {
            _mouseOver = false;
            ShowIcon();
            OptionUnhovered?.Invoke(_index);
        };
        Pressed += () => Callable.From(() => OptionPressed?.Invoke(_index)).CallDeferred();
        EmitSignal(SignalName.DescriptionChanged, _description);
        ShowIcon();
    }

    public void ShowOption(int index, string description, MapOptionLook look)
    {
        _index = index;
        _description = description;
        _look = look;
        if (!IsNodeReady())
            return;
        EmitSignal(SignalName.DescriptionChanged, description);
        ShowIcon();
    }

    private void ShowIcon()
    {
        var look = _mouseOver ? MapOptionLook.Hover : _look;
        var icon = look switch
        {
            MapOptionLook.Hover => HoverIcon,
            MapOptionLook.Active => ActiveIcon,
            _ => NormalIcon,
        };
        if (icon is not null)
            EmitSignal(SignalName.IconChanged, icon);
    }
}
