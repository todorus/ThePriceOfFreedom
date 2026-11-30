#nullable enable

using Godot;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// The start menu's dev tools: a container that shows only in a debug build (the editor's runs and debug exports),
/// never in a release export. Every dev tool goes inside it, so hiding the container hides them all; a designer can
/// move the container anywhere in the menu without rewiring anything.
/// </summary>
public partial class DevToolsNode : VBoxContainer
{
    public override void _Ready() => Visible = OS.IsDebugBuild();
}
