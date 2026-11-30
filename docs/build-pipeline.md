# Build pipeline

`azure-pipelines.yml` is an Azure DevOps pipeline that runs on every push to `main`. It has four stages:

| Stage | Runs on | What it does |
| --- | --- | --- |
| **Verify** | `ubuntu-latest` | `dotnet test --solution InteractiveFiction.sln`, then the headless Godot verification scenes from [tests/godot/README.md](../tests/godot/README.md) |
| **Build** | one agent per platform, in parallel | Stamps the run's [build number](#build-number) into the project, exports each platform with its preset from `export_presets.cfg`, zips the export folder and publishes the zip as a pipeline artifact: `the-price-of-freedom-linux.zip` and `the-price-of-freedom-win.zip` |
| **Smoke test** | one agent per platform, in parallel | Downloads each published zip, unpacks it and starts the game in it, to check it gets to the start menu and shows the run's build number ([smoke test](#smoke-test)) |
| **Upload** | two jobs in parallel | Releases the zips: pushes them to the itch.io project with butler, and uploads them to a Google Drive folder with rclone |

Each stage only starts once the previous one succeeded, so only zips that passed the smoke test are released.

## Running another branch

Pushes to other branches and pull requests do not start the pipeline. To check a fix on a branch without releasing
it, run the pipeline by hand (Pipelines → the pipeline → *Run pipeline*) and pick the branch. Verify, Build and
Smoke test run as usual, and the zips stay downloadable from the run's artifacts. Upload is skipped for any branch
but `main` (its condition checks `Build.SourceBranch`), so nothing reaches itch.io or Google Drive.

## Files

| Path | Contents |
| --- | --- |
| `azure-pipelines.yml` | Trigger, the platform list, the three stages |
| `.azure-pipelines/templates/godot-export-job.yml` | The export job, run as a matrix over the platform list |
| `.azure-pipelines/templates/smoke-test-job.yml` | The smoke test job, run as a matrix over the platform list on the published zips |
| `.azure-pipelines/templates/install-godot.yml` | Installs the Godot editor and, for exports, the export templates (cached) |
| `.azure-pipelines/scripts/` | The PowerShell scripts those run; they work on Linux, Windows and macOS agents |
| `.azure-pipelines/scripts/run-export-smoke-test.ps1` | Starts an export and checks that it gets to the start menu ([smoke test](#smoke-test)) |
| `.azure-pipelines/scripts/set-build-number.ps1` | Writes the build number into `project.godot` before the export ([build number](#build-number)) |

Godot skips folders whose name starts with a dot, so `.azure-pipelines/` never appears in the editor or an export.

The Godot version is the `godotVersion` variable in `azure-pipelines.yml`. Keep it equal to the `Godot.NET.Sdk`
version in `InteractiveFiction.csproj`. Godot comes from the official GitHub releases. The export templates (about
1 GB) are downloaded once per agent OS and cached; changing the version starts a new cache.

## Build number

Every export carries the run's build number, `Build.BuildNumber` (Azure DevOps' default format, `yyyyMMdd.r`, e.g.
`20261123.1`; itch.io gets the same number as its version). The start menu shows it in its bottom-right corner, as
`Build 20261123.1` (see [start-menu.md](../src/menu/docs/start-menu.md#build-number)).

The number travels in Godot's own project setting `application/config/version`, which the export packs with the
rest of the project settings. The repository holds no version: the export job's *Stamp build number* step runs
`.azure-pipelines/scripts/set-build-number.ps1`, which writes `config/version="<number>"` into the `[application]`
section of the agent's `project.godot` right before the import and the export. Nothing is committed. The step fails
when the number is empty or holds a quote, backslash or line break, so no release export goes out without it.

## Smoke test

The Smoke test stage tests the release artifacts themselves: for every platform, a job on that platform's agent image
(`.azure-pipelines/templates/smoke-test-job.yml`) downloads the zip the Build stage published, the same file the
Upload stage releases, unpacks it, and starts `exportFile` in it with `.azure-pipelines/scripts/run-export-smoke-test.ps1`:
headless, with `--verbose`, for 600 frames, with Godot's log written to a file in the agent's temp folder (never
into the export). The job needs only the scripts from the repository, so it checks out without LFS files. The step
fails, and so does the run, before anything is released, when:

- the log does not show `SceneSwitcherNode: 'res://scenes/start_menu.tscn' is running.` (the scene switcher logs
  this line for every scene it switches to, in release builds too);
- the log does not show `BuildNumberNode: build '<Build.BuildNumber>'.` (the start menu logs the build number it
  shows), so the zip carries another build's number or none;
- the log has `Failed loading scene`, `Cannot open file '` or `Failed loading resource`;
- the game does not exit within 5 minutes;
- the game exits with a non-zero code, a crash on quitting included (the code is shown in hex too, since Windows
  reports its crash codes as negative numbers: `-1073740940` is `0xC0000374`, heap corruption).

Other `ERROR` lines do not fail it: a release build always logs one for the editor-only rider-plugin GDExtension.

The Windows build used to crash on quitting with `0xC0000374`: the bungee addon's closed-source prebuilt DLL freed
memory on the wrong heap while Godot unloaded its GDExtensions. The addon's native class is now built from source for
Windows as well as Linux ([addons/bungee/src/README.md](../addons/bungee/src/README.md)), so a crash on exit is a
real failure again.

The stage runs a matrix over the platform list, so every entry gets it and none can opt out. The script
runs `exportFile` directly (the Linux binary, the Windows `.exe`); for macOS it unpacks a `.zip` and runs the
executable in `<name>.app/Contents/MacOS/`, or takes a `.app` as it is. An export it cannot resolve to an executable
fails the step.

It catches what only shows on the platform the export is for. A Windows agent's disk is case-insensitive: when the
repository had both `Assets/` and `assets/`, Git checked them out into one folder, the export stored the game's
resources under the wrong name, and the Windows build closed right after the splash screen while the Linux build
worked (see [Resource folders](architecture.md#resource-folders-mandatory)).

## Setup in Azure DevOps

No secret, account name or id is in the repository. They all live in Azure DevOps.

1. **Create the pipeline.** Go to Pipelines → New pipeline → GitHub, pick this repository, then *Existing Azure
   Pipelines YAML file* → `/azure-pipelines.yml`.
2. **Configure credentials and destinations separately.** Follow the
   [credential setup walkthrough](azure-devops-setup.md) to create the variable group `Jam-Release-Auth`.
   It contains `BUTLER_API_KEY`, marked **secret**. On the pipeline, open **Edit → Variables** and add
   these project-specific values as non-secret variables:

   | Variable | Value |
   | --- | --- |
   | `ITCH_PROJECT` | The itch.io project as `<user>/<game>`, as in `https://<user>.itch.io/<game>` |
   | `GDRIVE_SHARED_DRIVE_ID` | The Shared Drive's id: the last part of its URL when the Shared Drive is open |
   | `GDRIVE_FOLDER_ID` | The target folder's id: the last part of its URL when the folder is open |

3. **Upload the service account key** as the secure file `gdrive-service-account.json` (Pipelines → Library →
   Secure files). Create the key in Google Cloud:
   1. Enable the Google Drive API in a project.
   2. Create a service account in it.
   3. Under Keys → Add key → JSON, download the key.
4. **Share the Shared Drive** (or just the target folder) with the service account's e-mail address, as
   *Content manager*. A service account has no storage of its own, so it can only upload into a Shared Drive,
   not into someone's My Drive.
5. **Authorize the resources.** The first run stops and asks to permit the pipeline to use the variable group and
   the secure file. Permit both (or open each in Library → Pipeline permissions and add the pipeline).

The pipeline hands each secret only to the step that needs it, through an environment variable. Azure DevOps
masks secret values in the logs. If a required credential or destination is missing, the step fails with its name.

## Uploads

- **itch.io**: each zip goes to its own channel (`linux`, `windows`), with the build number as the version.
  itch.io tags a channel's platform from its name.
- **Google Drive**: each zip is uploaded under its own name. A file with that name is replaced, so the folder
  always holds the latest build of each platform. The zips were called `datarunner-linux.zip` and
  `datarunner-win.zip` before the game was renamed to The Price of Freedom; those old files are not replaced
  and can be deleted from the folder by hand.

## Adding a platform (e.g. macOS)

1. In Godot, add an export preset for it (Project → Export), named e.g. `macOS`.
2. Add an entry to the `platforms` list in `azure-pipelines.yml`:

   ```yaml
   macos:
     imageName: macos-latest
     preset: macOS
     artifactName: the-price-of-freedom-mac
     exportFile: ThePriceOfFreedom.zip
     itchChannel: mac
   ```

The export matrix, the [smoke test](#smoke-test) matrix, the itch.io push and the Drive upload all follow the list. The
install scripts already know where Godot and its templates live on macOS (`.azure-pipelines/scripts/GodotPlatform.ps1`).
The smoke test needs the export to hold a `.app` (as the macOS preset's `.zip` does), and the game must get to its
start menu headless on the macOS agent.

## Public source repo

Game Off asks for the game's source in a public GitHub repository: `todorus/ThePriceOfFreedom`. It holds the code
only, as snapshots without this repository's history. `tools/PublicExport/export.sh [target-dir]` (default
`../ThePriceOfFreedom`) replaces the working tree of a clone of it with the tracked files at this repository's
`HEAD`, and commits them as `Source snapshot of interactive-fiction <sha>`. It does not push. It needs a clean
working tree here, and makes no commit when nothing changed.

It leaves out:

- every file stored in git LFS, as decided by `.gitattributes` (art, audio, fonts, models, native binaries);
- `Assets/` (the Synty packs, which may not be redistributed);
- every `.svg` image and the addons' native `bin/` folders;
- every `.tscn` and `.tres` file that embeds mesh or image data as text (the bike, the traffic cars, the gantries);
- the narrative: `content/stories/`, the characters' `barks/`, `barks.md` and `bark_sheets/`, and
  `docs/narrative-design.md`;
- `tmp/`, `.claude/`, `.gitattributes`, `InteractiveFiction.csproj.old` and `tools/PublicExport/`;
- the `.import` and `.uid` files of everything it leaves out.

The voice actors and artists asked that their work not be used to train AI models, which is why no asset goes into
the public repository. The script stops if a file it would export is binary or over 1 MB. Add such a file to its
exclusions. The public repository gets `tools/PublicExport/README.md` as its README and
`tools/PublicExport/LICENSE` (all rights reserved, view only) as its licence.

## Notes

- The Windows preset has *Modify Resources* on, but the agent has no rcedit, so Godot warns and the exe keeps
  the default icon and no version info. Setting the rcedit path in the agent's editor settings would fix it.
- The Verify job and each Build job pull the git LFS files, so each run uses LFS bandwidth for them. The Smoke
  test jobs check out without LFS files.
- The Godot scenes that need a GPU or a display (building lines, nav display capture, map click, map options
  capture) and the fork jolt probe are not run by the pipeline. The list of scenes it runs is in
  `.azure-pipelines/scripts/run-godot-verifications.ps1`.
- `project.godot` turns off *Convert Text Resources to Binary* (`editor/export/convert_text_resources_to_binary`), so
  the export packs `.tscn` and `.tres` files as text. When it converts them, Godot's export loads every scene and
  instantiates it in the editor to repack it. That runs the `[Tool]` C# scripts and gives the C# resources wrappers
  that the GC collects between files. When a later file reuses one of those cached resources before its wrapper is
  finalized, the editor (a debug build) stops at `FATAL: Condition "gchandle.is_released()"`: exit code 134 on Linux,
  `-1073741795` (`0xC000001D`) on Windows. It depends on when the GC runs, so it broke a different platform's export
  from one run to the next. With the conversion off, the export loads no scenes at all. Turn it back on only with a
  Godot version that fixes this. Running the finalizers before each file does not help: under a forced race, it made
  the crash happen every time.
