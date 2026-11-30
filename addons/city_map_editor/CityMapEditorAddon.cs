#if TOOLS
using Godot;
using InteractiveFiction.Roads.Nodes;

namespace InteractiveFiction.Addons.CityMapEditor;

/// <summary>
/// The script <c>plugin.cfg</c> names, so the plugin's entry point; everything it does lives in
/// <see cref="RoadNetworkEditorPlugin"/>, in <c>src/roads/nodes/</c>.
/// </summary>
[Tool]
public partial class CityMapEditorAddon : RoadNetworkEditorPlugin
{
}
#endif
