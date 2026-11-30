#nullable enable
using System;
using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Driving.Nodes;

/// <summary>
/// Renders <c>scenes/driving/traffic_car.tscn</c> with each material of its palette, once with the line overlay and once
/// without, and saves both to the folder given as <c>--out=&lt;folder&gt;</c> after <c>--</c> (default
/// <c>/tmp/car-lines</c>). For every material it checks that the overlay draws lines (enough pixels change), that
/// every changed pixel is the line colour (or darker, behind the glass), and that lines are drawn inside the body, not only on its silhouette.
/// It needs a real renderer, not headless.
/// </summary>
public partial class CarLinesCaptureNode : Node
{
    private const int MinimumLinePixels = 2000;
    private const int MinimumInnerLinePixels = 500;
    private string _out = "/tmp/car-lines";

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            foreach (var arg in OS.GetCmdlineUserArgs())
                if (arg.StartsWith("--out="))
                    _out = arg["--out=".Length..];
            DirAccess.MakeDirRecursiveAbsolute(_out);
            await Capture();
            GD.Print($"CAR LINES CAPTURE PASSED: saved to {_out}");
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            VerificationExit.Quit(this, 1);
        }
    }

    private async Task Capture()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color(0.45f, 0.5f, 0.6f),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.6f, 0.6f, 0.7f),
        };
        AddChild(new WorldEnvironment { Environment = environment });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-50, 30, 0) });
        var ground = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(40, 40) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.25f, 0.27f, 0.3f) },
        };
        AddChild(ground);

        var car = VerificationScene.Load("res://scenes/driving/traffic_car.tscn").Instantiate<CarNode>();
        AddChild(car);
        var body = car.GetNode<CarMaterialMeshNode>("SM_Veh_Future_01");
        var lines = body.MaterialOverlay;
        Check(lines is ShaderMaterial, "the car body has no line overlay");
        Check(car.GetNode<MeshInstance3D>("SM_Veh_Future_01/SM_Veh_Future_01SteeringW").MaterialOverlay == lines,
            "the steering wheel does not share the body's line overlay");
        var lineColor = (Color)((ShaderMaterial)lines!).GetShaderParameter("line_color");

        var views = new (string Name, Vector3 Eye)[]
        {
            ("front", new Vector3(3.2f, 2.2f, -4.6f)),
            ("rear", new Vector3(-3.0f, 3.4f, 5.0f)),
        };
        var camera = new Camera3D { Fov = 40 };
        AddChild(camera);
        camera.MakeCurrent();

        var backgrounds = new Image[views.Length];
        car.Visible = false;
        for (var view = 0; view < views.Length; view++)
        {
            camera.LookAtFromPosition(views[view].Eye, new Vector3(0, 0.7f, 0));
            backgrounds[view] = await Snapshot();
        }
        car.Visible = true;

        Check(body.Materials.Count > 0, "the car has no material palette");
        for (var index = 0; index < body.Materials.Count; index++)
        {
            var name = $"{(char)('a' + index)}";
            body.MaterialOverride = body.Materials[index];
            for (var at = 0; at < views.Length; at++)
            {
                var view = views[at];
                _background = backgrounds[at];
                camera.LookAtFromPosition(view.Eye, new Vector3(0, 0.7f, 0));
                body.MaterialOverlay = null;
                var plain = await Snapshot();
                body.MaterialOverlay = lines;
                var lined = await Snapshot();
                plain.SavePng($"{_out}/car-{name}-{view.Name}-plain.png");
                lined.SavePng($"{_out}/car-{name}-{view.Name}.png");
                Compare(plain, lined, lineColor, $"{name}/{view.Name}");
            }
        }
    }

    private void Compare(Image plain, Image lined, Color lineColor, string label)
    {
        int changed = 0, wrong = 0, inner = 0;
        var width = plain.GetWidth();
        var height = plain.GetHeight();
        for (var y = 2; y < height - 2; y++)
            for (var x = 2; x < width - 2; x++)
            {
                var before = plain.GetPixel(x, y);
                var after = lined.GetPixel(x, y);
                if (Distance(before, after) < 0.02f)
                    continue;
                changed++;
                // A line is the line colour, or seen through the windscreen, a tint of it: never lighter than before.
                if (Distance(after, lineColor) > 0.08f && after.Luminance > before.Luminance - 0.02f)
                    wrong++;
                // Inner line: the plain image is car (not background or ground) all around, a few pixels out.
                if (IsCar(plain, x - 4, y) && IsCar(plain, x + 4, y) && IsCar(plain, x, y - 4) && IsCar(plain, x, y + 4))
                    inner++;
            }
        GD.Print($"{label}: {changed} line pixels, {inner} inner, {wrong} not lines");
        Check(changed >= MinimumLinePixels, $"{label}: only {changed} pixels changed with lines");
        Check(wrong <= changed / 100, $"{label}: {wrong} changed pixels are not the line colour");
        Check(inner >= MinimumInnerLinePixels, $"{label}: only {inner} inner line pixels");
    }

    private Image? _background;

    private bool IsCar(Image plain, int x, int y)
    {
        x = Math.Clamp(x, 0, plain.GetWidth() - 1);
        y = Math.Clamp(y, 0, plain.GetHeight() - 1);
        return Distance(plain.GetPixel(x, y), _background!.GetPixel(x, y)) > 0.02f;
    }

    private static float Distance(Color a, Color b) =>
        Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

    private async Task<Image> Snapshot()
    {
        for (var frame = 0; frame < 4; frame++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        image.Convert(Image.Format.Rgba8);
        return image;
    }
}
