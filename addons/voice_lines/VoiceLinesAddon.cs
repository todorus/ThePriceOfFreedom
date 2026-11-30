#if TOOLS
using Godot;
using InteractiveFiction.Voice.Nodes;

namespace InteractiveFiction.Addons.VoiceLines;

/// <summary>
/// The script <c>plugin.cfg</c> names, so the plugin's entry point; everything it does lives in
/// <see cref="VoiceLinesEditorPlugin"/>, in <c>src/voice/nodes/</c>.
/// </summary>
[Tool]
public partial class VoiceLinesAddon : VoiceLinesEditorPlugin
{
}
#endif
