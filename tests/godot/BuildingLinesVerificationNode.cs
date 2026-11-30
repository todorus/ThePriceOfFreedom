#nullable enable
using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using InteractiveFiction.Buildings.Nodes;

/// <summary>GPU regressions: run with a real Forward+ display, never the headless dummy renderer.</summary>
public partial class BuildingLinesVerificationNode : Node
{
    private SubViewport _view = null!;
    private CustomBuildingOutlineRenderer _renderer = null!;
    private Camera3D _camera = null!;
    private int _capture;
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
    private async Task Settle()
    {
        for (var i = 0; i < 12; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
    private Image Shot(string name)
    {
        GD.Print($"Rendered fixture: {name}");
        var image = _view.GetTexture().GetImage();
        image.SavePng($"/tmp/building-lines-{name}.png");
        return image;
    }
    private static float Bright(Color c) => Mathf.Max(c.R, Mathf.Max(c.G, c.B));
    private static int Lit(Image image, int x0, int y0, int x1, int y1) =>
        Enumerable.Range(y0, y1-y0).Sum(y => Enumerable.Range(x0, x1-x0).Count(x => Bright(image.GetPixel(x, y)) > 0.6f));
    public override async void _Ready()
    {
        try
        {
            Check(RenderingServer.GetCurrentRenderingMethod() == "forward_plus" && RenderingServer.GetRenderingDevice() is not null,
                "Rendered regressions require a real Forward+ renderer (omit --headless).");
            _view = new SubViewport { Size = new Vector2I(512,512), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(_view);
            _camera = new Camera3D { Position = new Vector3(0,0,5), Projection = Camera3D.ProjectionType.Orthogonal, Size = 4, Current = true,
                Environment = new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black,
                    TonemapMode = Godot.Environment.ToneMapper.Linear } };
            _view.AddChild(_camera);
            _renderer = new CustomBuildingOutlineRenderer();
            _view.AddChild(_renderer);
            var flat = Building(Quad(), Colors.Cyan);
            await Settle();
            var image = Shot("flat");
            Check(Lit(image,124,140,132,370) > 100, "Visible silhouette was not drawn.");
            Check(Lit(image,140,140,370,370) == 0, "Triangulation produced interior lines.");
            flat.Material!.SetShaderParameter("fill_color", Colors.Cyan);
            flat.Material.SetShaderParameter("highlight_fill_color", Colors.Red);
            flat.Material.SetShaderParameter("highlight_outline_color", Colors.Red);
            flat.SetHighlightAmount(1);
            await Settle();
            image = Shot("highlight-one");
            var fill = image.GetPixel(256,256);
            Check(fill.R > 0.6f && fill.G < 0.1f, "Alternate fill palette did not render.");
            var redEdge = false;
            for (var x = 124; x < 133; x++)
            {
                var pixel = image.GetPixel(x,256);
                redEdge |= pixel.R > 0.6f && pixel.G < 0.1f;
            }
            Check(redEdge, "Alternate outline palette did not render.");
            flat.SetHighlightAmount(0.5f);
            await Settle();
            fill = Shot("highlight-half").GetPixel(256,256);
            Check(fill.R > 0.3f && fill.G > 0.3f && Mathf.Abs(fill.R-fill.G) < 0.05f,
                "Fill midpoint does not mix palettes in linear color space.");
            flat.SetHighlightAmount(0);
            flat.Material.SetShaderParameter("fill_color", new Color(0,1,1,0.06f));
            flat.Material!.SetShaderParameter("outline_width", 3f);
            await Settle();
            Check(Bright(Shot("wide").GetPixel(130,256)) > 0.6f, "Per-instance width was ignored.");
            flat.Material.SetShaderParameter("outline_width", 0f);
            await Settle();
            Check(Lit(Shot("zero-width"),124,140,132,370) == 0, "Zero width still drew lines.");
            flat.Material.SetShaderParameter("outline_width", 1.25f);
            flat.Material.SetShaderParameter("outline_color", new Color(0,1,1,0));
            await Settle();
            Check(Lit(Shot("zero-opacity"),124,140,132,370) == 0, "Per-instance opacity was ignored.");
            flat.Material.SetShaderParameter("outline_color", Colors.Cyan);
            flat.Material.SetShaderParameter("outline_energy", 0f);
            await Settle();
            Check(Lit(Shot("zero-energy"),124,140,132,370) == 0, "Per-instance energy was ignored.");
            flat.Material.SetShaderParameter("outline_energy", 1f);
            flat.Hide();
            await Settle();
            Check(_renderer.CaptureCount == 0, "Hidden building remained in capture.");
            flat.Show();
            flat.Model = Model(Triangles([new(-1,-1,0),new(-1,1,0),new(1,-1,0),new(-1,1,0),new(1,1,0),new(1,-1,0)]));
            await Settle();
            Check(Lit(Shot("other-diagonal"),140,140,370,370) == 0, "Different triangulation produced a diagonal.");
            _camera.SetPerspective(60,0.1f,100);
            await Settle();
            image = Shot("perspective");
            Check(Lit(image,230,230,280,280) == 0 && Lit(image,0,0,512,512) > 100, "Perspective capture differs from scene camera.");
            _camera.SetFrustum(2,new Vector2(0.15f,0.1f),1,100);
            await Settle();
            image = Shot("frustum");
            Check(Lit(image,0,0,512,512) > 100, "Frustum camera failed to capture lines.");
            _camera.SetOrthogonal(4,0.05f,4000);
            flat.Rotation = new Vector3(0.3f,0.5f,0);
            await Settle();
            image = Shot("slope");
            Check(Lit(image,200,200,310,310) == 0, "Ordinary sloping depth gradients produced lines.");
            flat.QueueFree();
            await Settle();
            Check(_renderer.CaptureCount == 0, "Removal left a proxy.");
            var step = Building(Step(), Colors.Cyan);
            await Settle();
            image = Shot("step");
            Check(Lit(image,252,160,260,350) > 100, "Visible depth discontinuity is missing.");
            step.QueueFree();
            await Settle();
            var fold = Building(Fold(), Colors.Cyan);
            await Settle();
            image = Shot("fold");
            Check(Lit(image,252,160,260,350) > 100, "Sharp normal crease is missing.");
            fold.QueueFree();
            await Settle();
            var sphere = Building(new SphereMesh { Radius = 1, Height = 2, RadialSegments = 128, Rings = 64 }, Colors.Cyan);
            await Settle();
            image = Shot("curve");
            Check(Lit(image,190,190,320,320) == 0, "Smooth curved face produced a wireframe.");
            sphere.QueueFree();
            await Settle();
            var front = Building(Quad(), Colors.Cyan);
            var back = Building(new BoxMesh { Size = Vector3.One }, Colors.Red);
            back.Position = new Vector3(0,0,-1);
            await Settle();
            image = Shot("hidden");
            Check(Lit(image,200,200,310,310) == 0, "Rear custom surface contributed lines.");
            back.Position = new Vector3(1.2f,0,0.4f);
            await Settle();
            image = Shot("colors");
            Check(image.GetPixel(128,256).G > image.GetPixel(128,256).R + 0.2f, "Cyan instance lost its color.");
            Check(Enumerable.Range(330,140).Any(x => { var c=image.GetPixel(x,256); return c.R > c.G + 0.2f; }), "Second instance lost its independent red color.");
            // Opaque depth must mask lines, while transparent fill remains visible elsewhere.
            var occluder = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.5f,3,0.1f) }, Position = new Vector3(-1,0,1),
                MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.Black } };
            _view.AddChild(occluder);
            await Settle();
            image = Shot("occlusion");
            Check(Lit(image,125,160,131,350) == 0, "Lines ignored opaque scene depth.");
            occluder.QueueFree();
            // Transparent marker with later priority must draw after outlines.
            var markerMaterial = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(1,0,1,1), RenderPriority = 1,
                NoDepthTest = true };
            var marker = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.2f,0.3f) }, Position = new Vector3(-1,0,2), MaterialOverride = markerMaterial };
            _view.AddChild(marker);
            await Settle();
            image = Shot("marker");
            Check(image.GetPixel(128,256).R > 0.9f && image.GetPixel(128,256).G < 0.1f, "Marker did not draw over lines.");
            marker.QueueFree();
            _view.Size = new Vector2I(640,384);
            _camera.Size = 5;
            _camera.Position += new Vector3(0.2f,0.1f,0);
            await Settle();
            Check(_renderer.CaptureSize == _view.Size, "Capture did not resize with viewport.");
            Shot("resize");
            front.QueueFree(); back.QueueFree();
            await Settle();
            var tower = VerificationScene.Load("res://scenes/tower.tscn").Instantiate<CustomBuildingNode>();
            tower.Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/buildings/nodes/hologram_mesh.gdshader"), RenderPriority = -10 };
            tower.Material.SetShaderParameter("fill_color",new Color(0,1,1,0.08f));
            tower.Material.SetShaderParameter("outline_color",Colors.Cyan);
            tower.RenderChanged += _renderer.OnRenderChanged;
            _view.AddChild(tower);
            await Settle();
            var bounds = tower.GetChildren(true).OfType<MeshInstance3D>().Single().Mesh.GetAabb();
            var center = bounds.GetCenter();
            var extent = Mathf.Max(bounds.Size.X,Mathf.Max(bounds.Size.Y,bounds.Size.Z));
            _camera.SetPerspective(40,0.01f,100);
            _camera.Position = center + new Vector3(1,0.6f,1.5f).Normalized() * extent * 2.2f;
            _camera.LookAt(center);
            await Settle();
            Check(Lit(Shot("tower"),0,0,640,384) > 100, "Actual tower produced no visible outlines.");
            // Keep fixture viewports alive until every GPU readback has completed.
            var towerView = _view;
            _view = new SubViewport { Size = new Vector2I(1024,768), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
            AddChild(_view);
            var city = VerificationScene.Load("res://scenes/city_map.tscn").Instantiate<Node3D>();
            _view.AddChild(city);
            await Settle();
            Check(city.GetNode<CustomBuildingOutlineRenderer>("CityMap/CustomBuildingOutlines").CaptureCount == 1, "City map did not capture its tower.");
            Shot("city");
            var cityView = _view;
            _view = towerView;
            await ScaledWindow(tower);
            _view.QueueFree();
            cityView.QueueFree();
            await Settle();
            GD.Print("BUILDING LINES VERIFICATION PASSED");
            VerificationExit.Quit(this);
        }
        catch(Exception error) { GD.PushError(error.ToString()); VerificationExit.Quit(this, 1); }
    }
    private async Task ScaledWindow(CustomBuildingNode tower)
    {
        var window = GetWindow();
        window.ContentScaleSize = new Vector2I(640,360);
        window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        // Keep the real tower and its camera framing, but render through a scaled native window.
        var originalRenderer = _renderer;
        _renderer = new CustomBuildingOutlineRenderer();
        AddChild(_renderer);
        _camera.Reparent(this);
        tower.RenderChanged -= originalRenderer.OnRenderChanged;
        tower.RenderChanged += _renderer.OnRenderChanged;
        tower.Reparent(this);
        foreach (var size in new[] { new Vector2I(800,450), new Vector2I(1600,900), new Vector2I(800,450) })
        {
            window.Size = size;
            await Settle();
            var capture = _renderer.GetChildren(true).OfType<SubViewport>().Single();
            var effect = (InteractiveFiction.Buildings.Rendering.BuildingOutlineEffect)
                capture.GetCamera3D().Compositor.CompositorEffects.Single();
            var logical = (Vector2I)window.GetVisibleRect().Size;
            var lines = (Vector2I)effect.Lines.GetSize();
            var depth = (Vector2I)effect.SurfaceDepth.GetSize();
            var image = window.GetTexture().GetImage();
            var output = image.GetSize();
            GD.Print($"Scaled window: logical={logical}, window={window.Size}, capture={capture.Size}, lines={lines}, depth={depth}, output={output}");
            image.SavePng($"/tmp/building-lines-tower-window-{size.X}x{size.Y}.png");
            Check(logical == new Vector2I(640,360), "Scaled-window fixture lost its fixed logical base.");
            Check(window.Size == size && output == size, "Native window did not render at the requested size.");
            Check(capture.Size == size && lines == size && depth == size && effect.IsReadyFor(size),
                "Outline capture and GPU outputs must match rendered window pixels, not the logical viewport.");
            Check(Lit(image,0,0,size.X,size.Y) > 100, "Scaled-window tower lost its outlines.");
        }
        tower.Hide();
        _camera.Position = new Vector3(0,0,5);
        _camera.Rotation = Vector3.Zero;
        _camera.SetOrthogonal(4.5f,0.05f,100);
        var flat = Building(Quad(), Colors.Cyan);
        flat.Reparent(this);
        var occluder = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.5f,3,0.1f) }, Position = new Vector3(1,0,1),
            MaterialOverride = new StandardMaterial3D
                { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = Colors.Black },
        };
        AddChild(occluder);
        var markerMesh = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(0.2f,0.3f) }, Position = new Vector3(-1,0,2),
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = Colors.Magenta,
                RenderPriority = 1, NoDepthTest = true,
            },
        };
        AddChild(markerMesh);
        int? previousWidth = null;
        foreach (var size in new[] { new Vector2I(800,450), new Vector2I(1600,900), new Vector2I(800,450) })
        {
            window.Size = size;
            await Settle();
            var image = window.GetTexture().GetImage();
            image.SavePng($"/tmp/building-lines-window-pixels-{size.X}x{size.Y}.png");
            var left = size.X / 2 - size.Y * 2 / 9;
            var right = size.X - left;
            var row = size.Y / 2 + size.Y / 10;
            var width = Lit(image,left-5,row,left+5,row+1);
            GD.Print($"Scaled window line width: window={size}, lit pixels={width}, authored width=1.25");
            Check(width > 0 && width <= 4 && (!previousWidth.HasValue || Math.Abs(width-previousWidth.Value) <= 1),
                "Default line width did not stay sharp and consistent in rendered pixels.");
            previousWidth = width;
            Check(Lit(image,right-5,row,right+5,row+1) == 0, "Scaled-window lines ignored opaque depth.");
            var marker = image.GetPixel(left,size.Y/2);
            Check(marker.R > 0.9f && marker.B > 0.9f && marker.G < 0.1f, "Scaled-window marker did not draw over lines.");
        }
        tower.QueueFree();
        flat.QueueFree();
        occluder.QueueFree();
        markerMesh.QueueFree();
        _camera.QueueFree();
        _renderer.QueueFree();
        _renderer = originalRenderer;
        await Settle();
    }
    private CustomBuildingNode Building(Mesh mesh, Color color)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://src/buildings/nodes/hologram_mesh.gdshader"), RenderPriority = -10 };
        material.SetShaderParameter("fill_color", new Color(color.R,color.G,color.B,0.06f));
        material.SetShaderParameter("outline_color", new Color(color.R,color.G,color.B,1));
        material.SetShaderParameter("outline_width",1.25f);
        var building = new CustomBuildingNode { Model = Model(mesh), Material = material };
        building.Connect(CustomBuildingNode.SignalName.RenderChanged,Callable.From<InteractiveFiction.Buildings.Dto.CustomBuildingRenderDto>(_renderer.OnRenderChanged),
            _capture++ % 2 == 0 ? 0 : (uint)ConnectFlags.Deferred);
        _view.AddChild(building);
        return building;
    }
    private static PackedScene Model(Mesh mesh)
    {
        var root = new MeshInstance3D { Mesh = mesh };
        var scene = new PackedScene();
        Check(scene.Pack(root) == Error.Ok,"Packing failed.");
        root.Free();
        return scene;
    }
    private static ArrayMesh Triangles(Vector3[] points, Vector3[]? normals = null)
    {
        var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        if(normals is not null) arrays[(int)Mesh.ArrayType.Normal] = normals;
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays); return mesh;
    }
    private static ArrayMesh Quad() => Triangles([new(-1,-1,0),new(-1,1,0),new(1,1,0),new(-1,-1,0),new(1,1,0),new(1,-1,0)]);
    private static ArrayMesh Step() => Triangles([
        new(-1,-1,0),new(-1,1,0),new(0,1,0),new(-1,-1,0),new(0,1,0),new(0,-1,0),
        new(0,-1,-0.5f),new(0,1,-0.5f),new(1,1,-0.5f),new(0,-1,-0.5f),new(1,1,-0.5f),new(1,-1,-0.5f)]);
    private static ArrayMesh Fold() => Triangles([
        new(-1,-1,-0.7f),new(-1,1,-0.7f),new(0,1,0),new(-1,-1,-0.7f),new(0,1,0),new(0,-1,0),
        new(0,-1,0),new(0,1,0),new(1,1,-0.7f),new(0,-1,0),new(1,1,-0.7f),new(1,-1,-0.7f)]);
}
