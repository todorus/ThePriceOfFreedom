#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlipsAndBlops.EventBus.Model;
using BlipsAndBlops.EventBus.Nodes;
using BlipsAndBlops.Scenes.Events;
using BlipsAndBlops.Scenes.Nodes;
using Godot;
using InteractiveFiction.Characters.Models;
using InteractiveFiction.Driving.Events;
using InteractiveFiction.Driving.Nodes;
using InteractiveFiction.Locations.Events;
using InteractiveFiction.Locations.Models;
using InteractiveFiction.Menu.Nodes;
using InteractiveFiction.SaveGames.Events;
using InteractiveFiction.SaveGames.Models;
using InteractiveFiction.SaveGames.Nodes;
using InteractiveFiction.Story.Events;
using InteractiveFiction.Story.Nodes;
using InteractiveFiction.World.Events;

/// <summary>
/// Plays the save game through the real main scene, the <c>SaveGame</c> autoload and the start menu's buttons, with
/// the city map playing <c>mission_story.ink.json</c> as its own story (not an import, so it is saved). It saves to a
/// file of its own, so the player's save is left alone. See <c>src/savegame/docs/save-game.md</c>.
/// </summary>
public partial class SaveGameVerificationNode : Node
{
    private const string StoryFile = "res://tests/godot/mission_story.ink.json";
    private const string SavePath = "user://save-game-verification.json";
    private const string CityMap = "res://scenes/city_map.tscn";
    private const string StartMenu = "res://scenes/start_menu.tscn";
    private const string Driving = "res://scenes/driving/driving.tscn";
    private static readonly LocationId Garage = new("garage");
    private static readonly LocationId HighGarden = new("high_garden");

    private readonly List<IDomainEvent> _events = [];
    private EventBusNode _bus = null!;
    private Node _main = null!;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public override async void _Ready()
    {
        var save = GetTree().Root.GetNodeOrNull<SaveGameNode>("SaveGame");
        var playerSave = save?.SavePath;
        try
        {
            Check(save is not null, "There is no SaveGame autoload.");
            save!.SavePath = SavePath;
            DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
            await Verify();
            GD.Print($"SAVE GAME VERIFICATION PASSED ({(OS.GetCmdlineUserArgs().Contains("--deferred") ? "deferred" : "direct")} connections): a new game started without asking, the map hub was saved, nothing was saved while driving, Continue went on from the hub with the world as saved, a new game over a save asked first and started afresh, the debug button cleared the save, the menu opened on New game without a save and on Continue with one, Quit follows Credits, and the dev tools show only in a debug build while the toast still shows without them.");
            Finish(save, playerSave, 0);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GD.PrintErr("Events: " + string.Join(", ", _events.Select(e => e.GetType().Name)));
            Finish(save, playerSave, 1);
        }
    }

    private void Finish(SaveGameNode? save, string? playerSave, int code)
    {
        DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
        if (save is not null && playerSave is not null)
            save.SavePath = playerSave;
        VerificationExit.Quit(this, code);
    }

    private async Task Verify()
    {
        _main = VerificationScene.Load("res://scenes/main.tscn").Instantiate();
        _bus = _main.GetNode<EventBusNode>("EventBus");
        var switcher = _main.GetNode<SceneSwitcherNode>("SceneSwitcher");
        _bus.DomainEvent += dto => _events.Add(dto.Value);
        // The city map plays the test story as its own, so it is saved like the campaign.
        var deferred = OS.GetCmdlineUserArgs().Contains("--deferred");
        switcher.SceneLoaded += root =>
        {
            if (deferred)
                Defer(root);
            foreach (var story in Descendants(root).OfType<StoryNode>())
            {
                story.PlaysImportedStory = false;
                story.StoryPath = StoryFile;
            }
        };
        AddChild(_main);

        // No save: Continue and Clear save are greyed out, and a new game starts without asking.
        var menu = await AtStartMenu(0);
        Check(menu.Continue.Disabled, "Continue can be pressed without a save game.");
        Check(menu.ClearSave.IsVisibleInTree() == OS.IsDebugBuild(), $"Clear save shows {menu.ClearSave.IsVisibleInTree()} in a debug build {OS.IsDebugBuild()}.");
        Check(menu.ClearSave.Disabled, "Clear save can be pressed without a save game.");
        Check(GetViewport().GuiGetFocusOwner() == menu.Start, $"Without a save the menu opens on {GetViewport().GuiGetFocusOwner()?.Name}, not New game.");
        CheckMenuButtons(menu);
        var asked = false;
        menu.Start.ConfirmationRequested += () => asked = true;
        var mark = _events.Count;
        menu.Start._Pressed();
        await Until(() => Since<SaveGameNewStartedEvent>(mark), "the new game");
        Check(!asked, "A new game without a save game asked to replace it.");
        Check(Since<StorySuspensionDroppedEvent>(mark) is not null, "The new game did not drop the suspended story.");

        // The map hub is saved, at the turn it offers.
        var hub = await Until(() => Since<MapOptionsOfferedEvent>(mark), "the mission offered on the map", 30);
        var saved = await Until(() => Since<SaveGameSavedEvent>(mark), "the hub saved");
        Check(saved.StoryId == StoryFile && saved.Turn == hub.Turn, $"Saved {saved.StoryId} at turn {saved.Turn}, the hub is turn {hub.Turn}.");
        var file = ReadSave();
        Check(file.Story.Id == StoryFile && file.Story.Turn == hub.Turn, "The save file does not hold the hub.");
        Check(file.World.ContainsKey("characters") && file.World.ContainsKey("time") && file.World.ContainsKey("items"),
            $"The save file's world holds {string.Join(", ", file.World.Keys)}.");

        // A snapshot for a turn the story does not offer is rejected; the story is untouched.
        Publish(new StorySnapshotRequestedEvent("verify-snapshot", hub.StoryId, hub.Turn + 5));
        await Until(() => _events.OfType<StorySnapshotRejectedEvent>().FirstOrDefault(e => e.RequestId == "verify-snapshot"), "the snapshot's rejection");

        // Picking the mission drives; leaving mid-drive saves nothing.
        mark = _events.Count;
        Publish(new MapOptionChosenEvent(hub.StoryId, hub.Turn, 0));
        await Until(() => Since<SceneChangedEvent>(mark, e => e.ScenePath == Driving), "the driving scene", 30);
        await Frames(10);
        Publish(new SceneChangeRequestedEvent(StartMenu));
        menu = await AtStartMenu(mark);
        Check(Since<SaveGameSavedEvent>(mark) is null, "The game was saved while driving.");
        Check(ReadSave().Story.Turn == hub.Turn, "The save moved on while driving.");
        await Until(() => menu.Continue.Disabled ? null : "enabled", "Continue enabled by the save");
        Check(!menu.ClearSave.Disabled == OS.IsDebugBuild(), "Clear save does not follow the save game in a debug build.");
        Check(GetViewport().GuiGetFocusOwner() == menu.Continue, $"With a save the menu opens on {GetViewport().GuiGetFocusOwner()?.Name}, not Continue.");

        // Continue goes on from before the drive: the same hub, the mission offered again.
        mark = _events.Count;
        menu.Continue._Pressed();
        var continued = await Until(() => Since<SaveGameContinuedEvent>(mark), "the continue");
        Check(continued.StoryId == StoryFile, $"Continued {continued.StoryId}.");
        var again = await Until(() => Since<MapOptionsOfferedEvent>(mark), "the hub offered again", 30);
        Check(again.Turn == hub.Turn && again.Options.SequenceEqual(hub.Options),
            $"Continue offered {string.Join(", ", again.Options)} at turn {again.Turn}, not the hub's turn {hub.Turn}.");
        var source = Since<StorySourceAnsweredEvent>(mark);
        Check(source?.Suspended is { Id: StoryFile } suspended && suspended.Turn == hub.Turn, "The story did not go on from the save.");
        Check(Since<StoryLineEvent>(mark) is null, "The story read a line rather than offering the hub again.");

        // The drive, completed this time: the player is at High Garden at the next hub, which is saved.
        mark = _events.Count;
        Publish(new MapOptionChosenEvent(again.StoryId, again.Turn, 0));
        await Until(() => Since<SceneChangedEvent>(mark, e => e.ScenePath == Driving), "the driving scene", 30);
        var clock = await Until(() => Descendants(_main).OfType<DriveClockNode>().FirstOrDefault(node => node.IsInsideTree()), "the drive clock");
        await Until(() => Since<DriveRequestedEvent>(mark), "the drive request");
        await Frames(2);
        clock.OnBikeMoved(Vector3.Zero, 3100f);
        var next = await Until(() => Since<MapOptionsOfferedEvent>(mark), "the conversation after the drive", 30);
        var afterDrive = await Until(() => Since<SaveGameSavedEvent>(mark), "the hub after the drive saved");
        Check(afterDrive.Turn == next.Turn && next.Turn > hub.Turn, $"Saved turn {afterDrive.Turn} after the drive; the map offers {next.Turn}.");
        Check(ReadSave().World["characters"].ToJsonString().Contains("high_garden"), "The save does not hold the player at High Garden.");

        // Back to the menu and Continue: the world is put back as saved, the player at High Garden.
        mark = _events.Count;
        Publish(new SceneChangeRequestedEvent(StartMenu));
        menu = await AtStartMenu(mark);
        await Until(() => menu.Continue.Disabled ? null : "enabled", "Continue enabled by the save");
        menu.Continue._Pressed();
        await Until(() => Since<SaveGameContinuedEvent>(mark), "the second continue");
        var reset = Since<WorldStateChangedEvent>(mark, e => e.RequestId?.EndsWith("#reset", StringComparison.Ordinal) == true);
        var loaded = Since<WorldStateChangedEvent>(mark, e => e.RequestId?.EndsWith("#load", StringComparison.Ordinal) == true);
        Check(reset is not null && loaded is not null && loaded.Revision > reset.Revision, "The world was not reset and then loaded.");
        Check(PlayerLocation(reset!) != HighGarden, "The reset world already had the player at High Garden.");
        Check(PlayerLocation(loaded!) == HighGarden, $"Continue put the player at {PlayerLocation(loaded!)}.");
        var resumed = await Until(() => Since<MapOptionsOfferedEvent>(mark), "the conversation offered again", 30);
        Check(resumed.Turn == next.Turn && resumed.Options.SequenceEqual(next.Options), "Continue did not offer the conversation again.");
        Check(resumed.Options.SequenceEqual([MapOption.Conversation(0, Garage, "Back to the garage")]),
            $"The map offers {string.Join(", ", resumed.Options)}.");

        // New game over a save: it asks first; cancelling keeps the save, confirming starts afresh.
        mark = _events.Count;
        Publish(new SceneChangeRequestedEvent(StartMenu));
        menu = await AtStartMenu(mark);
        await Until(() => menu.Continue.Disabled ? null : "enabled", "Continue enabled by the save");
        asked = false;
        menu.Start.ConfirmationRequested += () => asked = true;
        menu.Start._Pressed();
        await Frames(2);
        Check(asked && menu.Confirm.Visible, "A new game over a save game did not ask first.");
        Check(Since<SaveGameNewRequestedEvent>(mark) is null, "A new game started before the player confirmed.");
        menu.Confirm.EmitSignal(AcceptDialog.SignalName.Canceled);
        menu.Confirm.Hide();
        await Frames(2);
        Check(FileAccess.FileExists(SavePath) && Since<SaveGameNewRequestedEvent>(mark) is null, "Cancelling the new game touched the save.");
        menu.Start._Pressed();
        await Frames(2);
        menu.Confirm.EmitSignal(AcceptDialog.SignalName.Confirmed);
        await Until(() => Since<SaveGameNewStartedEvent>(mark), "the confirmed new game");
        Check(Since<SaveGameStatusEvent>(mark, e => !e.Exists) is not null, "The new game kept the old save.");
        var fresh = Since<WorldStateChangedEvent>(mark, e => e.RequestId?.EndsWith("#reset", StringComparison.Ordinal) == true);
        Check(fresh is not null && PlayerLocation(fresh) != HighGarden, "The new game kept the player at High Garden.");
        var first = await Until(() => Since<MapOptionsOfferedEvent>(mark), "the first hub of the new game", 30);
        Check(first.Turn == hub.Turn && first.Options.SequenceEqual(hub.Options), "The new game did not start the story from the top.");
        await Until(() => Since<SaveGameSavedEvent>(mark), "the new game's hub saved");

        // Clear save, a debug tool: the save is gone and Continue is greyed out.
        mark = _events.Count;
        Publish(new SceneChangeRequestedEvent(StartMenu));
        menu = await AtStartMenu(mark);
        await Until(() => menu.ClearSave.Disabled ? null : "enabled", "Clear save enabled by the save");
        menu.ClearSave._Pressed();
        await Until(() => Since<SaveGameClearedEvent>(mark), "the save cleared");
        Check(!FileAccess.FileExists(SavePath), "Clear save left the save file.");
        await Until(() => menu.Continue.Disabled ? "disabled" : null, "Continue greyed out again");
    }

    private sealed record Menu(Node Root, NewGameButtonNode Start, ContinueButtonNode Continue, ClearSaveButtonNode ClearSave, ConfirmationDialog Confirm);

    /// <summary>
    /// Quit follows Credits, and the dev tools container (its header, Driving test, Clear save and the import) shows
    /// only in a debug build. The import holds the toast the save game buttons use, which still shows with the dev
    /// tools hidden.
    /// </summary>
    private void CheckMenuButtons(Menu menu)
    {
        var credits = menu.Root.GetNode<Button>("Menu/Buttons/Credits");
        var quit = menu.Root.GetNodeOrNull<QuitButtonNode>("Menu/Buttons/Quit");
        Check(quit is not null, "The start menu has no Quit button.");
        Check(quit!.IsVisibleInTree() && !quit.Disabled && quit.GetIndex() == credits.GetIndex() + 1,
            $"Quit shows {quit.IsVisibleInTree()}, disabled {quit.Disabled}, at {quit.GetIndex()} after Credits at {credits.GetIndex()}.");

        var devTools = menu.Root.GetNode<DevToolsNode>("DevTools");
        Check(devTools.Visible == OS.IsDebugBuild(), $"The dev tools show {devTools.Visible} in a debug build {OS.IsDebugBuild()}.");
        foreach (var name in new[] { "Label", "Driving", "ClearSave", "StoryImport" })
        {
            var tool = devTools.GetNodeOrNull<CanvasItem>(name);
            Check(tool is not null && tool.IsVisibleInTree() == OS.IsDebugBuild(),
                $"The dev tool {name} shows {tool?.IsVisibleInTree()} in a debug build {OS.IsDebugBuild()}.");
        }

        var toast = devTools.GetNode<ToastNode>("StoryImport/Overlay/Toast");
        var shown = devTools.Visible;
        devTools.Visible = false;
        toast.ShowMessage("Verifying the toast with the dev tools hidden.");
        Check(toast.IsVisibleInTree(), "The toast does not show while the dev tools are hidden.");
        devTools.Visible = shown;
    }

    /// <summary>The start menu once it is in, after the event at <paramref name="mark"/>, with its save game buttons told the status.</summary>
    private async Task<Menu> AtStartMenu(int mark)
    {
        await Until(() => Since<SceneChangedEvent>(mark, e => e.ScenePath == StartMenu), "the start menu", 30);
        var root = await Until(() => Descendants(_main).FirstOrDefault(node => node.Name == "StartMenu" && node.IsInsideTree() && !node.IsQueuedForDeletion()), "the start menu node");
        await Until(() => Since<SaveGameStatusEvent>(mark), "the save game's status");
        await Frames(2);
        return new Menu(
            root,
            root.GetNode<NewGameButtonNode>("Menu/Buttons/Start"),
            root.GetNode<ContinueButtonNode>("Menu/Buttons/Continue"),
            root.GetNode<ClearSaveButtonNode>("DevTools/ClearSave"),
            root.GetNode<ConfirmationDialog>("NewGameConfirm"));
    }

    private static SaveGame ReadSave() =>
        SaveGameFormat.Read(FileAccess.GetFileAsString(SavePath)) is SaveGameRead.Loaded loaded
            ? loaded.Save
            : throw new Exception($"The save file '{SavePath}' cannot be read.");

    private static LocationId? PlayerLocation(WorldStateChangedEvent state) =>
        state.World.PlayerCharacter() is { } player ? state.World.LocationNow(player.Id) : null;

    private T? Since<T>(int mark, Func<T, bool>? match = null) where T : class, IDomainEvent =>
        _events.Skip(mark).OfType<T>().FirstOrDefault(e => match?.Invoke(e) ?? true);

    private void Publish(IDomainEvent value) => _bus.OnDomainEvent(new DomainEventDto { Value = value });

    private async Task<T> Until<T>(Func<T?> find, string what, double seconds = 10) where T : class
    {
        var deadline = Time.GetTicksMsec() + (ulong)(seconds * 1000);
        while (true)
        {
            if (find() is { } found)
                return found;
            if (Time.GetTicksMsec() > deadline)
                throw new Exception($"Timed out waiting for {what}.");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Makes every persisted connection in the scene deferred, as the campaign verification's deferred pass does.</summary>
    private static void Defer(Node root)
    {
        foreach (var node in Descendants(root).Prepend(root))
        foreach (var signal in node.GetSignalList())
        {
            var name = signal["name"].AsStringName();
            foreach (var connection in node.GetSignalConnectionList(name))
            {
                var flags = connection["flags"].AsUInt32();
                var callable = connection["callable"].AsCallable();
                if ((flags & (uint)ConnectFlags.Persist) == 0 || (flags & (uint)ConnectFlags.Deferred) != 0 || !IsInstanceValid(callable.Target)) continue;
                node.Disconnect(name, callable);
                node.Connect(name, callable, flags | (uint)ConnectFlags.Deferred);
            }
        }
    }

    private static IEnumerable<Node> Descendants(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            yield return child;
            foreach (var descendant in Descendants(child))
                yield return descendant;
        }
    }
}
