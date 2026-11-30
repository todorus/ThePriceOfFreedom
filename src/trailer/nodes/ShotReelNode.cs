#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Trailer.Dto;
using InteractiveFiction.Trailer.Models;

namespace InteractiveFiction.Trailer.Nodes;

/// <summary>
/// The shots of the scene, and capturing them. Every direct child that is a shot (<see cref="IShot"/>: a
/// <see cref="ShotStillNode"/> or a <see cref="ShotMoveNode"/>) is one, in the order of the children. In the running
/// scene the screen renders at <see cref="Resolution"/>, whatever the window's size, and the keys pick and capture shots:
/// <list type="bullet">
/// <item>Page Down and Page Up show the next and the previous shot.</item>
/// <item>F12 captures the shot shown: one image for a still, one per frame for a move.</item>
/// <item>Shift+F12 captures every shot.</item>
/// </list>
/// Images are saved under <see cref="OutputFolder"/>, and their full paths printed. Run with <c>-- --capture-all</c> (or
/// <c>-- --shot=Name</c>) to capture as soon as the shot is ready and quit.
/// </summary>
[Tool]
[GlobalClass]
public partial class ShotReelNode : Node
{
    /// <summary>
    /// Where the camera shown is, every frame, its field of view, and which way the scenery streams across the screen
    /// past the bike. Connect it to the fog's and the motion blur's <c>OnCameraFramed</c>.
    /// </summary>
    [Signal] public delegate void FramedEventHandler(Transform3D transform, float fieldOfView, Vector2 flow);

    private readonly Queue<IShot> _queue = new();
    private List<IShot> _shots = [];
    private ShotArgs _args = ShotArgs.None;
    private RidePose? _hero;
    private int _current;
    private bool _settled;
    private bool _capturing;
    private Vector2 _flow = Vector2.Left;

    /// <summary>The size every image is rendered and saved at.</summary>
    [ExportCategory("Capture")]
    [Export] public Vector2I Resolution { get; set; } = new(3840, 2160);

    /// <summary>Where the images are saved. <c>user://</c> is the game's own data folder; the full path is printed.</summary>
    [Export] public string OutputFolder { get; set; } = "user://shots";

    /// <summary>
    /// How many frames every image waits after its shot is shown before it is taken, so the volumetric fog, which
    /// blends over several frames, settles.
    /// </summary>
    [Export(PropertyHint.Range, "1,60,1")]
    public int SettleFrames { get; set; } = 8;

    public override void _Ready()
    {
        if (Engine.IsEditorHint())
            return;

        var window = GetWindow();
        window.ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
        window.ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
        window.ContentScaleSize = new Vector2I(Mathf.Max(Resolution.X, 16), Mathf.Max(Resolution.Y, 16));

        _shots = GetChildren().OfType<IShot>().ToList();
        _args = ShotArgs.Parse(OS.GetCmdlineUserArgs());
        if (_shots.Count == 0)
            GD.PushWarning($"{Name}: no shots; add a ShotStillNode or a ShotMoveNode under it.");
        else
            _shots[0].Show(0);
        GD.Print($"{Name}: {_shots.Count} shots ({string.Join(", ", _shots.Select(shot => shot.ShotName))}). "
            + "Page Down/Up to pick, F12 to capture the shot shown, Shift+F12 to capture all. Saving to "
            + ProjectSettings.GlobalizePath(OutputFolder));
    }

    public override string[] _GetConfigurationWarnings() =>
        GetChildren().OfType<IShot>().Any() ? [] : ["Add a ShotStillNode or a ShotMoveNode as a child: each is a shot."];

    /// <summary>The staged shot, for where the bike is. Connect the shot root's <c>Staged</c> here.</summary>
    public void OnStaged(ShotStageDto stage)
    {
        _hero = stage.Hero;
        _settled = false;
    }

    /// <summary>The bike has settled at the hero point. Connect the rider's <c>Settled</c> here.</summary>
    public void OnSettled()
    {
        _settled = true;
        if (_args.Batch && !_capturing)
        {
            foreach (var shot in _shots.Where(shot => _args.Captures(shot.ShotName)))
                _queue.Enqueue(shot);
            _ = Capture(_args.Quit);
        }
        else if (_queue.Count > 0 && !_capturing)
            _ = Capture(false);
    }

    public override void _Process(double delta)
    {
        if (Engine.IsEditorHint() || GetViewport().GetCamera3D() is not { } camera)
            return;
        if (_hero is { } hero)
        {
            var at = new Vector3(hero.Position.X, 0.5f, hero.Position.Y);
            var back = at - new Vector3(hero.Heading.X, 0, hero.Heading.Y);
            if (!camera.IsPositionBehind(at) && !camera.IsPositionBehind(back))
            {
                var flow = camera.UnprojectPosition(back) - camera.UnprojectPosition(at);
                if (flow.LengthSquared() > 1e-6f)
                    _flow = flow.Normalized();
            }
        }

        EmitSignal(SignalName.Framed, camera.GlobalTransform, camera.Fov, _flow);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Engine.IsEditorHint() || _capturing || _shots.Count == 0
            || @event is not InputEventKey { Pressed: true, Echo: false } key)
            return;
        switch (key.Keycode)
        {
            case Key.Pagedown:
                Pick(_current + 1);
                break;
            case Key.Pageup:
                Pick(_current - 1);
                break;
            case Key.F12:
                foreach (var shot in key.ShiftPressed ? _shots : [_shots[_current]])
                    _queue.Enqueue(shot);
                if (_settled)
                    _ = Capture(false);
                else
                    GD.Print($"{Name}: capturing once the bike has settled.");
                break;
            default:
                return;
        }

        GetViewport().SetInputAsHandled();
    }

    private void Pick(int index)
    {
        _current = ((index % _shots.Count) + _shots.Count) % _shots.Count;
        _shots[_current].Show(0);
        GD.Print($"{Name}: showing {_shots[_current].ShotName}.");
    }

    private async Task Capture(bool quit)
    {
        _capturing = true;
        var folder = OutputFolder.TrimEnd('/');
        while (_queue.TryDequeue(out var shot))
        {
            var frames = Mathf.Max(shot.Frames, 1);
            for (var frame = 0; frame < frames; frame++)
            {
                shot.Show(frame);
                for (var i = 0; i < Mathf.Max(SettleFrames, 1); i++)
                    await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

                var path = $"{folder}/{ShotMove.FileName(shot.ShotName, frame, frames)}";
                var global = ProjectSettings.GlobalizePath(path);
                DirAccess.MakeDirRecursiveAbsolute(global.GetBaseDir());
                var image = GetViewport().GetTexture().GetImage();
                var error = image.SavePng(global);
                if (error == Error.Ok)
                    GD.Print($"{Name}: saved {global} ({image.GetWidth()}x{image.GetHeight()})");
                else
                    GD.PushError($"{Name}: could not save {global}: {error}");
            }
        }

        _capturing = false;
        if (_shots.Count > 0)
            _shots[_current].Show(0);
        if (quit)
            GetTree().Quit();
    }
}
