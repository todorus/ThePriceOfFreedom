#if TOOLS
#nullable enable
using System;
using System.Linq;
using Godot;
using InteractiveFiction.Buildings.Nodes;

/// <summary>Opt-in editor preview check; open only building-lines-editor-verification.tscn with --editor.</summary>
[Tool]
public partial class BuildingLinesEditorVerificationNode : Node3D
{
    private int _frames;
    public override void _Process(double delta)
    {
        if (!Engine.IsEditorHint() || ++_frames != 180) return;
        try
        {
            var renderer = GetNode<CustomBuildingOutlineRenderer>("Map/CityMap/CustomBuildingOutlines");
            var viewport = EditorInterface.Singleton.GetEditorViewport3D(0);
            if (renderer.CaptureCount != 1 || renderer.CaptureSize != (Vector2I)viewport.GetVisibleRect().Size)
                throw new Exception("Editor capture does not match the primary editor viewport.");
            var camera = viewport.GetCamera3D();
            var capture = renderer.GetChildren(true).OfType<SubViewport>().Single();
            if (!capture.GetCamera3D().GlobalTransform.IsEqualApprox(camera.GetCameraTransform()))
                throw new Exception("Editor capture did not follow the editor camera.");
            viewport.GetTexture().GetImage().SavePng("/tmp/building-lines-editor.png");
            GD.Print("BUILDING LINES EDITOR VERIFICATION PASSED");
            VerificationExit.Quit(this);
        }
        catch (Exception error) { GD.PushError(error.ToString()); VerificationExit.Quit(this, 1); }
    }
}
#endif
