# Art pipeline status

An editor plugin that records how far each art asset has come: **Placeholder**, **AI generated** or
**Release**. It is part of blipsblops and has no ties to the game.

## Using it

1. Build the C# project (Alt+B), then enable **Art Pipeline Status** under
   Project Settings → Plugins (it is enabled in this project).
2. Select one or more textures, models or audio files in the FileSystem dock. The **Art Pipeline**
   dock (right side by default) shows their status, or *Mixed* when several differ.
3. Pick a status from the dropdown. It is saved at once, to every selected asset.

## Overview

The **Art Pipeline** tab at the top of the editor, next to 2D, 3D and Script, lists every art asset in
the project in a table: its preview, its file and its status. The line above the table counts how many
assets have each status.

- Click a row to select it, Ctrl+click to add or remove one, and Shift+click to select every row from
  the last clicked one. Shift+Up/Down extend the selection from the keyboard.
- Pick a status from the dropdown above the table to save it to every selected asset. It shows the
  selection's status, or *Mixed* when the selected assets differ.

The table follows the FileSystem dock: it is rebuilt when files are added, moved or deleted, and it
and the dock pick up each other's saves. Assets under `res://addons/` are left out of the table, as
they belong to plugins rather than the game. Previews come from the editor's own thumbnailer, the one
the FileSystem dock uses.

## Where the status lives

Each asset keeps its status in its own sidecar, its full file name plus `.artmeta`:

```
assets/weapons/rifle.png
assets/weapons/rifle.png.artmeta
```

```json
{
  "status": "AiGenerated"
}
```

`status` is `AiGenerated` or `Release`. A placeholder has no sidecar at all: setting an asset back to
Placeholder deletes it. A missing or unreadable sidecar reads as Placeholder. Because every asset has
its own file and there is no registry, two people changing different assets never edit the same file.

Godot knows no importer or resource type for `.artmeta`, so it neither imports nor lists the sidecars,
reimporting never touches them, and they are not exported. The plugin never reads or writes `.import`
files. Nothing at runtime reads a sidecar.

## What counts as art

`ArtAssets.Extensions` (`models/ArtAssets.cs`) lists them: textures (`png jpg jpeg webp svg tga bmp exr
hdr ktx dds`), models (`glb gltf fbx blend obj dae`) and audio (`wav ogg mp3`). Add an extension there
to track another kind of file.

## Moving, renaming and deleting

The plugin follows the FileSystem dock's `files_moved`, `folder_moved` and `file_removed` signals, so
a sidecar moves, renames and is deleted along with its asset when that happens in the editor. Not
followed:

- changes made outside the editor, such as `git mv` or a file manager. Move the `.artmeta` along
  yourself, or the asset reads as Placeholder again;
- duplicating an asset. The copy starts as Placeholder.

A sidecar left without its asset is harmless and ignored.

## Code

Everything lives in this addon, `addons/blipsblops_art_pipeline/`, and compiles into the game assembly, since
Godot registers C# scripts only from there. `BlipsAndBlops.ArtPipeline.csproj` compiles the same files against
GodotSharp alone, so the plugin cannot depend on the game or the rest of blipsblops (see
[Project structure](../../../docs/architecture.md#project-structure-mandatory)).

- `models/` — `ArtStatus`, `ArtAssets`, `ArtMetaStore`, `ArtStatusNames` and `ArtStatusSummary`, plain C# that
  never calls into Godot, tested in `tests/BlipsAndBlops.ArtPipeline.Tests/models/`.
- `nodes/` — `ArtPipelinePlugin` (the `EditorPlugin`), `ArtPipelineDock` and `ArtOverviewScreen` (the
  main screen), editor-only (`#if TOOLS`). The plugin feeds both views through its `SelectionChanged`,
  `InventoryChanged` and `StatusesChanged` signals, and raises `StatusesChanged` when either view emits
  `StatusesSaved`.
- `plugin.cfg` and `ArtPipelineAddon` — the manifest, and the script it names: an empty subclass of
  `ArtPipelinePlugin`.
