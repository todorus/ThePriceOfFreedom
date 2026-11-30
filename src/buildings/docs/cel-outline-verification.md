# Cel outline verification

Verified on Godot 4.7.2 Mono, Forward+, Vulkan/RADV (AMD Radeon Pro), 12 November 2026.
Defaults remain a 1% relative depth threshold, 30-degree normal threshold and 1.25-pixel line width.
The captured tower and city map support those defaults: visible recesses and folds retain inner lines,
flat/smooth faces have no triangle outlines, and map markers and labels remain readable.

## Building checks

- Forward+ rendered suite: **pass**, without shader or GPU binding errors. Covers duplicated vertices, alternate
  triangulations, slopes, steps, folds, a smooth sphere, silhouettes, rear-surface suppression, overlapping instance
  colors, width/opacity/energy changes, hiding/showing, opaque occlusion, marker ordering, movement/zoom/resizing,
  perspective/orthographic/frustum cameras, the actual tower FBX and the complete city map.
- Editor suite: **pass**. Capture resolution and transform match the primary editor viewport. The editor's external
  text-editor preference emits unrelated startup errors on this machine; no outline shader errors occurred.
- Geometry/footprint lifecycle suite: **pass**, including synchronous/deferred render and footprint connections,
  nested nonuniform transforms, authored normal preservation, generated face normals, replacement, stale snapshots,
  clearing, removal and reservation restoration.
- Compatibility renderer lifecycle: **pass**. Fill remains available and the shared renderer disables capture and
  exposes a Forward+ configuration warning.
- Normal game build and solution build: **pass**. Existing Godot SDK version warnings remain (game 4.7.2 vs addon
  check projects 4.7.1).

Rendered fixtures are saved by the suites as `/tmp/building-lines-*.png`, including `tower`, `city` and `editor`.
They are generated diagnostics rather than committed reference images. See [commands](../../../tests/godot/README.md).

## Scaled game-window regression

With `canvas_items` scaling and a fixed 640×360 logical base, the original renderer captured at 640×360 even
when the game window rendered at 800×450. The new rendered regression fails against that renderer on the
capture/output-size assertion. Capture size now follows `Window.Size` for game windows and `SubViewport.Size`
for subviewports; editor previews still use the primary 3D editor viewport. Zero-sized targets disable capture
without replacing buffers. Existing GPU replacement/readiness checks and the 1.25-pixel default are unchanged.

The final Forward+ suite passes and exits cleanly, with these settled diagnostics:

| Logical viewport | Window / output image | Capture / line texture / depth texture |
| --- | --- | --- |
| 640×360 | 800×450 | 800×450 |
| 640×360 | 1600×900 | 1600×900 |
| 640×360 | 800×450 | 800×450 |

The default-width fixture measures one lit pixel across the sampled straight edge at all three sizes;
opaque depth suppression and markers drawing over outlines pass at each size. Tower captures at 800×450 and
1600×900 show sharp silhouettes and inner lines with consistent pixel width. The city capture retains readable
markers and labels. Scaled-window fixtures are `/tmp/building-lines-tower-window-*.png` and
`/tmp/building-lines-window-pixels-*.png`.

Existing rendered checks, editor-preview checks and geometry/footprint lifecycle checks pass again, including
Compatibility disabled-capture checks. The normal game build passes with the existing Godot SDK version warnings.

## Broader checks

- Traffic: **pass on retry**. The first run aborted with Godot's `gchandle.is_released()` runtime error. The retry
  completed all cases, with an ObjectDB leak warning at shutdown.
- Detour, glance and mission integration: **pass**.
- Full .NET test assemblies: **1,105 passed, one explicit test not run, one failed**. The failing test is
  `FunctionsTests.EveryStory_HasTheSameCopy_BesideItsMainFile`: story function fixtures differ (and stale output
  story directories also lack function copies). This is the previously confirmed story-fixture failure.
  `dotnet test --solution InteractiveFiction.sln` aborted twice inside the .NET 10 CLR on this host; after a
  successful solution build, all three test assemblies were executed directly using `dotnet <test assembly>`.

## Scope

Static triangle meshes only; footprint reservations remain conservative bounding rectangles. Transparent fills
still show overlapping faces. Lines come only from the nearest visible custom surface. Preview uses the primary
3D editor pane, and GPU buffers are recreated on viewport resize before the overlay resumes. Procedural cuboid
outlines, roads, labels and scene content retain their existing rendering paths.
