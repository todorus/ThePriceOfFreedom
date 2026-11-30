#if TOOLS
#nullable enable
using System.Collections.Generic;
using BlipsAndBlops.ArtPipeline.Models;
using Godot;

namespace BlipsAndBlops.ArtPipeline.Nodes;

/// <summary>
/// Adds the <see cref="ArtPipelineDock"/> and the <see cref="ArtOverviewScreen"/> main screen, and keeps each art
/// asset's sidecar beside it as the FileSystem dock moves, renames and deletes assets. It never touches import settings: sidecars are files Godot does not import.
/// </summary>
[Tool]
public partial class ArtPipelinePlugin : EditorPlugin
{
    /// <summary>The FileSystem dock's selection, as <c>res://</c> paths, whenever it or the files on disk change.</summary>
    [Signal] public delegate void SelectionChangedEventHandler(string[] paths);

    /// <summary>Every art asset in the project, as <c>res://</c> paths, whenever the files on disk change.</summary>
    [Signal] public delegate void InventoryChangedEventHandler(string[] paths);

    /// <summary>A view saved statuses, so every view should read them again.</summary>
    [Signal] public delegate void StatusesChangedEventHandler();

    private ArtPipelineDock? _dock;
    private ArtOverviewScreen? _screen;
    private FileSystemDock? _files;
    private EditorFileSystem? _fileSystem;

    public override void _EnterTree()
    {
        _dock = new ArtPipelineDock();
        SelectionChanged += _dock.OnSelectionChanged;
        StatusesChanged += _dock.OnStatusesChanged;
        _dock.StatusesSaved += OnStatusesSaved;
        AddDock(_dock);
        _screen = new ArtOverviewScreen { Visible = false };
        InventoryChanged += _screen.OnInventoryChanged;
        StatusesChanged += _screen.OnStatusesChanged;
        _screen.StatusesSaved += OnStatusesSaved;
        EditorInterface.Singleton.GetEditorMainScreen().AddChild(_screen);
        _files = EditorInterface.Singleton.GetFileSystemDock();
        _files.SelectionChanged += OnSelectionChanged;
        _files.FilesMoved += OnFilesMoved;
        _files.FolderMoved += OnFolderMoved;
        _files.FileRemoved += OnFileRemoved;
        _fileSystem = EditorInterface.Singleton.GetResourceFilesystem();
        _fileSystem.FilesystemChanged += OnSelectionChanged;
        _fileSystem.FilesystemChanged += OnFilesystemChanged;
        OnSelectionChanged();
        OnFilesystemChanged();
    }

    public override void _ExitTree()
    {
        if (_files is not null)
        {
            _files.SelectionChanged -= OnSelectionChanged;
            _files.FilesMoved -= OnFilesMoved;
            _files.FolderMoved -= OnFolderMoved;
            _files.FileRemoved -= OnFileRemoved;
            _files = null;
        }
        if (_fileSystem is not null)
        {
            _fileSystem.FilesystemChanged -= OnSelectionChanged;
            _fileSystem.FilesystemChanged -= OnFilesystemChanged;
            _fileSystem = null;
        }
        if (_screen is not null)
        {
            InventoryChanged -= _screen.OnInventoryChanged;
            StatusesChanged -= _screen.OnStatusesChanged;
            _screen.StatusesSaved -= OnStatusesSaved;
            _screen.QueueFree();
            _screen = null;
        }
        if (_dock is not null)
        {
            SelectionChanged -= _dock.OnSelectionChanged;
            StatusesChanged -= _dock.OnStatusesChanged;
            _dock.StatusesSaved -= OnStatusesSaved;
            RemoveDock(_dock);
            _dock.QueueFree();
            _dock = null;
        }
    }

    public override bool _HasMainScreen() => true;

    public override string _GetPluginName() => "Art Pipeline";

    public override Texture2D _GetPluginIcon() => EditorInterface.Singleton.GetEditorTheme().GetIcon("ImageTexture", "EditorIcons");

    public override void _MakeVisible(bool visible)
    {
        if (_screen is not null)
            _screen.Visible = visible;
    }

    private void OnSelectionChanged() => EmitSignal(SignalName.SelectionChanged, EditorInterface.Singleton.GetSelectedPaths());

    private void OnFilesystemChanged()
    {
        var paths = new List<string>();
        if (_fileSystem?.GetFilesystem() is { } root)
            CollectArtAssets(root, paths);
        EmitSignal(SignalName.InventoryChanged, paths.ToArray());
    }

    // Walks what the editor scanned, so folders it skips (.godot, .gdignore'd ones) are skipped here too. Plugins'
    // own icons and screenshots under addons/ are not the game's art, so they are left out as well.
    private static void CollectArtAssets(EditorFileSystemDirectory folder, List<string> paths)
    {
        if (folder.GetPath() == "res://addons/")
            return;
        for (var file = 0; file < folder.GetFileCount(); file++)
        {
            var path = folder.GetFilePath(file);
            if (ArtAssets.IsArtAsset(path))
                paths.Add(path);
        }
        for (var subfolder = 0; subfolder < folder.GetSubdirCount(); subfolder++)
            CollectArtAssets(folder.GetSubdir(subfolder), paths);
    }

    private void OnStatusesSaved() => EmitSignal(SignalName.StatusesChanged);

    private static void OnFilesMoved(string oldFile, string newFile) =>
        Guard(oldFile, () => ArtMetaStore.Move(ProjectSettings.GlobalizePath(oldFile), ProjectSettings.GlobalizePath(newFile)));

    // Godot usually renames the whole folder, sidecars included, and reports each file in it to OnFilesMoved too.
    private static void OnFolderMoved(string oldFolder, string newFolder) =>
        Guard(oldFolder, () => ArtMetaStore.MoveFolder(ProjectSettings.GlobalizePath(oldFolder), ProjectSettings.GlobalizePath(newFolder)));

    private static void OnFileRemoved(string file) => Guard(file, () => ArtMetaStore.Remove(ProjectSettings.GlobalizePath(file)));

    private static void Guard(string path, System.Action keepSidecar)
    {
        try
        {
            keepSidecar();
        }
        catch (System.Exception e) when (e is System.IO.IOException or System.UnauthorizedAccessException)
        {
            GD.PushWarning($"Art Pipeline: could not keep the sidecar of {path} with it: {e.Message}");
        }
    }
}
#endif
