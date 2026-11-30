#nullable enable

using Godot;
using InteractiveFiction.Menu.Models;

namespace InteractiveFiction.Menu.Nodes;

/// <summary>
/// Hands the build number this export carries to a label. The pipeline stamps the run's build number into the
/// project setting <c>application/config/version</c> before it exports (see docs/build-pipeline.md); on
/// <c>_Ready</c> this node reads it, logs it for the smoke test and raises <see cref="BuildNumberChanged"/>.
/// </summary>
public partial class BuildNumberNode : Node
{
    private const string VersionSetting = "application/config/version";

    /// <summary>The text to show, such as <c>Build 20261123.1</c>; connect to the label's <c>set_text</c>.</summary>
    [Signal] public delegate void BuildNumberChangedEventHandler(string text);

    public override void _Ready()
    {
        var build = BuildNumber.FromVersion(ProjectSettings.GetSetting(VersionSetting, string.Empty).AsString());
        // The smoke test looks for this line to check the export carries the run's build number.
        GD.Print($"{nameof(BuildNumberNode)}: build '{build.Version}'.");
        EmitSignalBuildNumberChanged(build.Label);
    }
}
