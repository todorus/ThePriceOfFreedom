#if TOOLS
using BlipsAndBlops.ArtPipeline.Nodes;
using Godot;

namespace GameTemplate.addons.artpipeline;

/// <summary>
/// The script <c>plugin.cfg</c> names, so the plugin's entry point; everything it does lives in
/// <see cref="ArtPipelinePlugin"/>, in <c>nodes/</c>.
/// </summary>
[Tool]
public partial class ArtPipelineAddon : ArtPipelinePlugin
{
}
#endif
