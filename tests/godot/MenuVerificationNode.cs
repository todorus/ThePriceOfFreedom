#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using Godot;
using BlipsAndBlops.EventBus.Nodes;
using BlipsAndBlops.Scenes.Events;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Audio.Nodes;
using InteractiveFiction.Menu.Events;
using InteractiveFiction.Menu.Models;
using InteractiveFiction.Menu.Nodes;
using InteractiveFiction.Options.Authoring;
using InteractiveFiction.Options.Events;
using InteractiveFiction.Options.Models;
using InteractiveFiction.Options.Nodes;

/// <summary>
/// Checks the options screen (<c>scenes/options_screen.tscn</c>) against a real options owner, saving to a file of its
/// own, and a real <see cref="AudioVolumesNode"/>, wired by a small bus of its own so the game's autoloads and the
/// player's options file are left alone. Then checks the pause menu (<c>scenes/pause_menu.tscn</c>) with the real Esc key
/// and the controller's Options button, and that the scenes hold no dependency loop.
/// </summary>
public partial class MenuVerificationNode : Node
{
    private const string SavePath = "user://menu-verification.cfg";

    private readonly List<IDomainEvent> _published = new();
    private readonly List<IDomainEventConsumer> _consumers = new();

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        try
        {
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
            ProcessMode = ProcessModeEnum.Always;
            await CheckOptionsScreen();
            await CheckPauseMenu();
            CheckSceneDependencies();
            await CheckInTheGame();
            GD.Print("MENU VERIFICATION PASSED: the options screen shows the owner's volumes; opening it focuses the music slider; a slider moved asks for the change, which is saved and sets its bus's volume; a change from elsewhere moves the sliders without asking again; Left and Right step a focused slider once per push; Up, Down, Left, Right, Tab and Shift+Tab keep the focus inside the screen, also with buttons behind it and over the real start menu; ui_cancel and Back close it. Esc and the controller's Options button pause and resume the game, B resumes from the menu, the game's focus comes back on resuming, Options opens the options screen, Esc goes back from it to the menu and the Options button resumes from it; Exit asks for the start menu and stays paused until the menu leaves the tree. The scenes hold no dependency loop, and neither menu scene nor the credits reach a game scene. In the real main scene, Esc pauses the city map and the drive and Exit to start menu brings the start menu back, running.");
            Cleanup();
            VerificationExit.Quit(this);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            Cleanup();
            VerificationExit.Quit(this, 1);
        }
    }

    private static void Cleanup() => DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));

    /// <summary>Wires <paramref name="nodes"/> to one another as the event bus would, and runs their bus setup.</summary>
    private void Wire(params Node[] nodes)
    {
        foreach (var node in nodes)
        {
            if (node is IDomainEventConsumer consumer)
                _consumers.Add(consumer);
            if (node is IDomainEventPublisher publisher)
                publisher.EmitDomainEvent += Publish;
        }

        foreach (var participant in nodes.OfType<IBusParticipant>())
            participant.OnBusSetup();
    }

    private void Publish(DomainEventDto dto)
    {
        _published.Add(dto.Value);
        foreach (var consumer in _consumers.ToArray())
            consumer.OnDomainEvent(dto);
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);


    private async Task CheckOptionsScreen()
    {
        var owner = new GameOptionsNode
        {
            Defaults = GD.Load<GameOptionsResource>("res://content/options/game_options.tres"),
            SavePath = SavePath,
        };
        AddChild(owner);
        var volumes = new AudioVolumesNode();
        AddChild(volumes);
        var screen = VerificationScene.Load("res://scenes/options_screen.tscn").Instantiate<OptionsScreenNode>();
        AddChild(screen);
        var music = screen.GetNode<HSlider>("Center/Panel/Margin/Rows/MusicSlider");
        var voice = screen.GetNode<HSlider>("Center/Panel/Margin/Rows/VoiceSlider");
        var engine = screen.GetNode<HSlider>("Center/Panel/Margin/Rows/EngineSlider");
        var back = screen.GetNode<Button>("Center/Panel/Margin/Rows/Back");

        // Sliders away from the defaults, so showing the owner's options is seen.
        music.SetValueNoSignal(0.1);
        Wire(owner, volumes, screen);
        Check(Mathf.IsEqualApprox(music.Value, 0.7) && voice.Value == 1 && engine.Value == 1,
            $"the screen shows the owner's volumes, found {music.Value}, {voice.Value}, {engine.Value}");
        Check(Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(AudioServer.GetBusIndex("Music")), 0.7f),
            "the music bus starts at seventy percent");
        Check(!screen.Visible, "the screen starts hidden");

        var opened = 0;
        var closed = 0;
        screen.Opened += () => opened++;
        screen.Closed += () => closed++;
        screen.Open();
        Check(screen.Visible && opened == 1, "Open shows the screen and raises Opened once");
        Check(GetViewport().GuiGetFocusOwner() == music, $"opening focuses the music slider, found {GetViewport().GuiGetFocusOwner()?.Name}");

        _published.Clear();
        music.Value = 1;
        Check(owner.Current.Audio.MusicVolume == 1f &&
              Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(AudioServer.GetBusIndex("Music")), 1f),
            "the music slider can raise playback to the full mixed level");
        var saved = new ConfigFile();
        Check(saved.Load(SavePath) == Error.Ok && saved.GetValue("audio", "MusicVolume").AsSingle() == 1f,
            "the full music volume is saved over the lower default");
        music.Value = 0;
        Check(owner.Current.Audio.MusicVolume == 0f && AudioServer.IsBusMute(AudioServer.GetBusIndex("Music")),
            "the music slider can still mute playback");

        _published.Clear();
        music.Value = 0.5;
        var request = _published.OfType<GameOptionsChangeRequestedEvent>().ToList();
        Check(request.Count == 1 && request[0].Options.Audio.MusicVolume == 0.5f,
            $"moving a slider asks for the change once, published: {string.Join(", ", _published)}");
        Check(_published.OfType<GameOptionsChangedEvent>().Any(e => e.RequestId == request[0].RequestId),
            "the owner answers the change");
        Check(owner.Current.Audio.MusicVolume == 0.5f, $"the owner plays with the change, found {owner.Current.Audio}");
        Check(FileAccess.FileExists(SavePath), "the change is saved");
        Check(Mathf.IsEqualApprox(AudioServer.GetBusVolumeLinear(AudioServer.GetBusIndex("Music")), 0.5f),
            "the music bus plays at the new volume");
        Check(music.Value == 0.5, $"the slider stays where the player put it, found {music.Value}");

        _published.Clear();
        Publish(new DomainEventDto { Value = new GameOptionsChangedEvent(owner.Current with { Audio = owner.Current.Audio with { VoiceVolume = 0.25f } }) });
        Check(voice.Value == 0.25, $"a change from elsewhere moves the slider, found {voice.Value}");
        Check(_published.Count == 1, $"showing a change asks for nothing, published: {string.Join(", ", _published)}");

        // Left and Right step the focused slider once per push.
        _published.Clear();
        Input.ActionPress("Right");
        await Frame();
        await Frame();
        Input.ActionRelease("Right");
        await Frame();
        Check(Mathf.IsEqualApprox(music.Value, 0.55), $"Right steps the focused slider once, found {music.Value}");
        Input.ActionPress("Left");
        await Frame();
        Input.ActionRelease("Left");
        await Frame();
        Check(Mathf.IsEqualApprox(music.Value, 0.5), $"Left steps it back, found {music.Value}");
        Check(_published.OfType<GameOptionsChangeRequestedEvent>().Count() == 2, "each step asks for its change");

        // Up and Down stay inside the screen.
        Input.ActionPress("Up");
        await Frame();
        Input.ActionRelease("Up");
        await Frame();
        Check(GetViewport().GuiGetFocusOwner() == music, $"Up from the first slider keeps the focus, found {GetViewport().GuiGetFocusOwner()?.Name}");
        foreach (var expected in new Control[] { voice, engine, back, back })
        {
            Input.ActionPress("Down");
            await Frame();
            Input.ActionRelease("Down");
            await Frame();
            Check(GetViewport().GuiGetFocusOwner() == expected, $"Down moves to {expected.Name}, found {GetViewport().GuiGetFocusOwner()?.Name}");
        }

        await CheckFocusTrapped(screen, [music, voice, engine, back]);

        GetViewport().PushInput(new InputEventAction { Action = "ui_cancel", Pressed = true });
        Check(!screen.Visible && closed == 1, "ui_cancel closes the screen and raises Closed once");
        GetViewport().PushInput(new InputEventAction { Action = "ui_cancel", Pressed = true });
        Check(closed == 1, "ui_cancel does nothing while the screen is hidden");

        screen.Open();
        back.EmitSignal(BaseButton.SignalName.Pressed);
        Check(!screen.Visible && closed == 2, "Back closes the screen");

        screen.QueueFree();
        volumes.QueueFree();
        owner.QueueFree();
        await Frame();
        _consumers.Clear();
    }

    private async Task Step(StringName action)
    {
        Input.ActionPress(action);
        await Frame();
        Input.ActionRelease(action);
        await Frame();
    }

    /// <summary>
    /// Walks the shown <paramref name="screen"/> with every way the keys and the controller move the focus, and checks
    /// the focus never leaves it, as a menu's buttons behind it would take it.
    /// </summary>
    private async Task WalkInside(Control screen, Control start, string where)
    {
        void Inside(string step)
        {
            var owner = GetViewport().GuiGetFocusOwner();
            Check(owner is not null && screen.IsAncestorOf(owner),
                $"{step} keeps the focus inside the options screen {where}, found {owner?.GetPath()}");
        }

        start.GrabFocus();
        foreach (var action in new StringName[] { "Down", "Down", "Down", "Down", "Up", "Up", "Up", "Up", "Down", "Down", "Down" })
        {
            await Step(action);
            Inside(action);
        }

        // On Back: Godot's own left and right, and the focus chain.
        foreach (var action in new StringName[] { "ui_left", "ui_right" })
        {
            GetViewport().PushInput(new InputEventAction { Action = action, Pressed = true });
            Inside(action);
        }
        foreach (var shift in new[] { false, false, false, false, false, true, true, true, true, true })
        {
            GetViewport().PushInput(new InputEventKey { Keycode = Key.Tab, PhysicalKeycode = Key.Tab, ShiftPressed = shift, Pressed = true });
            Inside(shift ? "Shift+Tab" : "Tab");
        }
    }

    /// <summary>
    /// Puts a button behind each of <paramref name="rows"/>, a little below it, as a menu behind the screen has them,
    /// and checks the focus never reaches one.
    /// </summary>
    private async Task CheckFocusTrapped(OptionsScreenNode screen, Control[] rows)
    {
        // Godot looks for a neighbour under the topmost Control above the focus, so the menu and the screen share one,
        // as the start menu holds its options screen.
        var host = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(host);
        host.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        host.Size = GetViewport().GetVisibleRect().Size;
        screen.Reparent(host);
        await Frame();
        foreach (var row in rows)
        {
            var decoy = new Button { Text = "Behind", Size = new Vector2(row.Size.X, 8) };
            host.AddChild(decoy);
            host.MoveChild(decoy, 0);
            decoy.GlobalPosition = row.GlobalPosition + new Vector2(0, row.Size.Y + 2);
        }
        await Frame();
        Check(host.GetChildren().OfType<Button>().All(decoy => decoy.IsVisibleInTree() && decoy.Size.Y > 0),
            "the buttons behind the screen are shown");

        await WalkInside(screen, rows[0], "with buttons behind it");
        screen.Reparent(this);
        host.QueueFree();
        await Frame();
        rows[^1].GrabFocus();
    }

    private static InputEventKey Escape() => new() { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true };

    private static InputEventJoypadButton OptionsButton() => new() { ButtonIndex = JoyButton.Start, Pressed = true };

    private static InputEventJoypadButton BButton() => new() { ButtonIndex = JoyButton.B, Pressed = true };

    private void Press(InputEvent @event) => GetViewport().PushInput(@event);

    /// <summary>A stand-in for the game: counts the frames it processes, and holds a button with the focus.</summary>
    private sealed partial class Game : Node
    {
        public int Frames;

        public override void _Process(double delta) => Frames++;
    }

    private async Task CheckPauseMenu()
    {
        var owner = new GameOptionsNode
        {
            Defaults = GD.Load<GameOptionsResource>("res://content/options/game_options.tres"),
            SavePath = SavePath,
        };
        AddChild(owner);
        var game = new Game { ProcessMode = ProcessModeEnum.Pausable };
        AddChild(game);
        var choice = new Button { Text = "A dialog choice" };
        var hud = new CanvasLayer();
        game.AddChild(hud);
        hud.AddChild(choice);
        var pause = VerificationScene.Load("res://scenes/pause_menu.tscn").Instantiate<PauseMenuNode>();
        AddChild(pause);
        var screen = pause.GetNode<OptionsScreenNode>("OptionsScreen");
        var menu = pause.GetNode<Control>("Menu");
        var resume = pause.GetNode<Button>("Menu/Center/Buttons/Resume");
        var options = pause.GetNode<Button>("Menu/Center/Buttons/Options");
        var exit = pause.GetNode<Button>("Menu/Center/Buttons/Exit");
        var music = screen.GetNode<HSlider>("Center/Panel/Margin/Rows/MusicSlider");
        Wire(owner, pause, screen);
        await Frame();

        Check(pause.ProcessMode == ProcessModeEnum.Always, "the pause menu processes while the tree is paused");
        Check(pause.State == PauseState.Running && !GetTree().Paused && !menu.Visible, "the game starts running, the menu hidden");
        Check(InputMap.HasAction("pause") && InputMap.ActionHasEvent("pause", Escape()) && InputMap.ActionHasEvent("pause", OptionsButton()),
            "Esc and the controller's Options button are bound to pause");
        Check(InputMap.ActionHasEvent("ui_cancel", BButton()), "the controller's B is bound to ui_cancel");

        choice.GrabFocus();
        _published.Clear();
        Press(Escape());
        Check(GetTree().Paused && pause.State == PauseState.Paused, "Esc pauses the game");
        Check(menu.Visible && GetViewport().GuiGetFocusOwner() == resume, "the menu shows with Resume focused");
        Check(_published.SequenceEqual([new GamePausedEvent()]), $"pausing is published, published: {string.Join(", ", _published)}");
        var frames = game.Frames;
        await Frame();
        await Frame();
        Check(game.Frames == frames, "the game does not process while paused");

        _published.Clear();
        Press(Escape());
        Check(!GetTree().Paused && pause.State == PauseState.Running && !menu.Visible, "Esc again resumes the game");
        Check(_published.SequenceEqual([new GameResumedEvent()]), $"resuming is published, published: {string.Join(", ", _published)}");
        Check(GetViewport().GuiGetFocusOwner() == choice, $"the game's focus comes back, found {GetViewport().GuiGetFocusOwner()?.Name}");
        await Frame();
        Check(game.Frames > frames, "the game processes again");

        Press(OptionsButton());
        Check(GetTree().Paused, "the controller's Options button pauses the game");
        Press(OptionsButton());
        Check(!GetTree().Paused, "the controller's Options button resumes it");

        Press(Escape());
        Press(BButton());
        Check(!GetTree().Paused && pause.State == PauseState.Running, "B resumes from the menu");

        Press(Escape());
        resume.EmitSignal(BaseButton.SignalName.Pressed);
        Check(!GetTree().Paused, "Resume resumes the game");

        Press(Escape());
        options.EmitSignal(BaseButton.SignalName.Pressed);
        Check(pause.State == PauseState.Options && !menu.Visible && screen.Visible, "Options shows the options screen in place of the menu");
        Check(GetViewport().GuiGetFocusOwner() == music, "the options screen focuses the music slider");
        Press(Escape());
        Check(pause.State == PauseState.Paused && GetTree().Paused && menu.Visible && !screen.Visible,
            $"Esc on the options screen goes back to the menu, found {pause.State}, menu {menu.Visible}, screen {screen.Visible}");
        Check(GetViewport().GuiGetFocusOwner() == options, "the focus comes back to the Options button");

        options.EmitSignal(BaseButton.SignalName.Pressed);
        Press(OptionsButton());
        Check(pause.State == PauseState.Running && !GetTree().Paused && !screen.Visible && !menu.Visible,
            "the controller's Options button resumes straight from the options screen");

        _published.Clear();
        Press(Escape());
        exit.EmitSignal(BaseButton.SignalName.Pressed);
        var requested = _published.OfType<SceneChangeRequestedEvent>().ToList();
        Check(requested.Count == 1 && requested[0].ScenePath == "res://scenes/start_menu.tscn",
            $"Exit asks for the start menu, published: {string.Join(", ", _published)}");
        Press(Escape());
        Check(pause.State == PauseState.Exiting && GetTree().Paused, "the game stays paused while the start menu comes in");
        Check(ResourceLoader.Exists(requested[0].ScenePath), "the start menu scene exists");

        pause.QueueFree();
        await Frame();
        Check(!GetTree().Paused, "the tree is unpaused once the pause menu leaves it");

        game.QueueFree();
        owner.QueueFree();
        await Frame();
        _consumers.Clear();
    }

    private static string? Resolve(string dependency)
    {
        var path = dependency.Split("::")[^1];
        if (path.StartsWith("uid://"))
        {
            var id = ResourceUid.TextToId(path);
            path = ResourceUid.HasId(id) ? ResourceUid.GetIdPath(id) : dependency.Split("::")[0];
        }
        return path.StartsWith("res://") ? path : null;
    }

    private static IEnumerable<string> Scenes(string folder)
    {
        foreach (var file in DirAccess.GetFilesAt(folder))
            if (file.EndsWith(".tscn"))
                yield return $"{folder}/{file}";
        foreach (var sub in DirAccess.GetDirectoriesAt(folder))
            foreach (var scene in Scenes($"{folder}/{sub}"))
                yield return scene;
    }

    private static void CheckSceneDependencies()
    {
        var graph = new Dictionary<string, List<string>>();
        void Add(string path)
        {
            if (graph.ContainsKey(path))
                return;
            var dependencies = ResourceLoader.GetDependencies(path).Select(Resolve).OfType<string>()
                .Where(p => p.EndsWith(".tscn") || p.EndsWith(".tres") || p.EndsWith(".res")).Distinct().ToList();
            graph[path] = dependencies;
            foreach (var dependency in dependencies)
                Add(dependency);
        }

        foreach (var scene in Scenes("res://scenes"))
            Add(scene);
        Check(graph.ContainsKey("res://scenes/pause_menu.tscn") && graph["res://scenes/city_map.tscn"].Contains("res://scenes/pause_menu.tscn"),
            "the city map holds the pause menu");
        Check(graph["res://scenes/driving/driving.tscn"].Contains("res://scenes/pause_menu.tscn"), "the drive holds the pause menu");
        Check(graph["res://scenes/start_menu.tscn"].Contains("res://scenes/options_screen.tscn"), "the start menu holds the options screen");
        Check(graph["res://scenes/start_menu.tscn"].Contains("res://scenes/credits/credits.tscn"), "the start menu holds the credits");
        Check(graph["res://scenes/credits/credits.tscn"].Contains("res://scenes/credits/credits_screen.tscn"), "the credits hold the credits screen");
        Check(graph["res://scenes/city_map.tscn"].Contains("res://scenes/credits/credits_screen.tscn"), "the city map holds the credits screen");

        var state = new Dictionary<string, bool>(); // false: on the path, true: done
        void Visit(string node, List<string> path)
        {
            if (state.TryGetValue(node, out var done))
            {
                Check(done, $"the scenes hold a dependency loop: {string.Join(" -> ", path.SkipWhile(p => p != node).Append(node))}");
                return;
            }
            state[node] = false;
            path.Add(node);
            foreach (var dependency in graph[node])
                Visit(dependency, path);
            path.RemoveAt(path.Count - 1);
            state[node] = true;
        }
        foreach (var node in graph.Keys.ToList())
            Visit(node, new List<string>());

        HashSet<string> Reach(string from)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>([from]);
            while (stack.Count > 0)
                foreach (var dependency in graph[stack.Pop()])
                    if (seen.Add(dependency))
                        stack.Push(dependency);
            return seen;
        }
        string[] game = ["res://scenes/main.tscn", "res://scenes/start_menu.tscn", "res://scenes/city_map.tscn", "res://scenes/driving/driving.tscn"];
        // The menus and the credits go back to the start menu by path, so none of them may hold a game scene.
        foreach (var menu in new[]
                 {
                     "res://scenes/pause_menu.tscn", "res://scenes/options_screen.tscn",
                     "res://scenes/credits/credits.tscn", "res://scenes/credits/credits_screen.tscn",
                 })
        {
            var reached = Reach(menu);
            Check(!reached.Overlaps(game), $"{menu} reaches no game scene, reaches: {string.Join(", ", reached)}");
        }
    }

    /// <summary>Through the real main scene: Esc in the city map and in the drive, then Exit to start menu.</summary>
    private async Task CheckInTheGame()
    {
        var events = new List<IDomainEvent>();
        var main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        var bus = main.GetNode<EventBusNode>("EventBus");
        bus.DomainEvent += dto => events.Add(dto.Value);
        AddChild(main);

        async Task Until(Func<bool> condition, string what)
        {
            var deadline = Time.GetTicksMsec() + 60_000;
            while (!condition())
            {
                Check(Time.GetTicksMsec() < deadline, "timed out waiting for " + what);
                await Frame();
            }
        }

        async Task Key(Key key)
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
            await Frame();
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
            await Frame();
        }

        bool Running(string scene) => events.OfType<SceneChangedEvent>().LastOrDefault()?.ScenePath == scene;

        await Until(() => Running("res://scenes/start_menu.tscn"), "the start menu");
        var start = main.GetNode("SceneSwitcher").GetChild(0);
        var startOptions = start.GetNode<OptionsScreenNode>("OptionsScreen");
        start.GetNode<Button>("Menu/Buttons/Options").EmitSignal(BaseButton.SignalName.Pressed);
        await Frame();
        Check(startOptions.Visible, "the start menu's Options button opens the options screen");
        await WalkInside(startOptions, startOptions.GetNode<Control>("Center/Panel/Margin/Rows/MusicSlider"), "over the start menu");
        GetViewport().PushInput(new InputEventAction { Action = "ui_cancel", Pressed = true });
        Check(!startOptions.Visible && GetViewport().GuiGetFocusOwner() == start.GetNode<Button>("Menu/Buttons/Options"),
            "closing the options screen gives the focus back to the start menu's Options button");

        foreach (var (scene, argument) in new (string, IDomainEvent?)[]
                 {
                     ("res://scenes/city_map.tscn", null),
                     ("res://scenes/driving/driving.tscn", new DriveRequestedEvent(3000)),
                 })
        {
            bus.OnDomainEvent(new DomainEventDto { Value = new SceneChangeRequestedEvent(scene, argument) });
            await Until(() => Running(scene), scene);
            await Frame();
            var pause = main.GetNode("SceneSwitcher").GetChild(0).GetNode<PauseMenuNode>("PauseMenu");

            events.Clear();
            await Key(Godot.Key.Escape);
            Check(GetTree().Paused && pause.State == PauseState.Paused && events.OfType<GamePausedEvent>().Count() == 1,
                $"Esc pauses {scene}, found {pause.State}");
            await Key(Godot.Key.Escape);
            Check(!GetTree().Paused && events.OfType<GameResumedEvent>().Count() == 1, $"Esc resumes {scene}");

            await Key(Godot.Key.Escape);
            pause.GetNode<Button>("Menu/Center/Buttons/Exit").EmitSignal(BaseButton.SignalName.Pressed);
            await Until(() => Running("res://scenes/start_menu.tscn"), "the start menu after Exit");
            await Frame();
            Check(!GetTree().Paused, $"the start menu runs after leaving {scene}");
        }

        main.QueueFree();
        await Frame();
    }
}
