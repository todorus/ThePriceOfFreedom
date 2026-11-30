# Editing traffic cars

Open `scenes/driving/traffic_car.tscn`. Its `CarNode` root is an `AnimatableBody3D`: keep it
unscaled, facing −Z, with its origin at road level. Edit or replace the body meshes
in this scene; collision and headlights are authored here too.

The root's `Bounds` and `Collision.shape` share the same `BoxShape3D` resource.
Edit that box's size for the traffic width (X), height (Y) and length (Z). Keep
the collision centred above the origin at half its height; adjust mesh geometry
and lamp positions to fit. Do not make the two bounds resources unique from each
other. The spawner reads this box when preparing a drive.

## Adding a car type

Every car type is its own scene, built like `scenes/driving/traffic_car.tscn` (see
`scenes/driving/traffic_car2.tscn` for a second one): a `CarNode` root with its shared
`Bounds`/`Collision` box, its meshes and its lamps. To put it in the traffic:

1. Select `CarSpawner` in `scenes/driving/driving.tscn` and open **Traffic > Car Types**.
2. Add an element, choose **New CarTypeResource**, and drop the car's scene on its **Scene**.
3. Set its **Weight**: its share of the traffic relative to the other types. Weights 1 and 1 make
   half the cars each; 3 and 1 make three in four the first type; 0 leaves the type out without
   removing it.

The ratio holds over many cars, not exactly on every stretch of road: each car's type is picked
from its id and the drive's traffic seed (`Drive.SeedFor(DriveSeedPart.Traffic)`), so it never changes
while the car exists, the same drive always gives the same cars, and every new drive reshuffles them.

The traffic keeps every car as far apart as the largest type needs: the spawner takes the largest
width, height and length over all types' `Bounds`. A much longer type therefore spreads all
traffic out a little. An entry without a scene, or whose scene has no `CarNode` root or no valid
`Bounds`, is skipped with a warning on `CarSpawner`; traffic stops only when no type is left.

For each mesh that should receive the palette colour, attach `CarPaintMeshNode`
and connect the root's `Paint(color)` signal to its `OnPaint`. Materials are
duplicated per instance before painting. Standard materials keep their textures,
roughness, metallic settings and emission strength; only albedo and emission
colours change. Leave unpainted trim as ordinary meshes. Both material overrides
and mesh surface materials are supported.

For a textured mesh that should choose a complete material instead of a paint
colour, attach `CarMaterialMeshNode`. On `SM_Veh_Future_01`, populate its exported
`Materials` array with the allowed material resources. Each runtime instance
chooses one non-null entry with equal probability in `_Ready` and assigns it to
Geometry's `Material Override`. Empty or entirely null palettes keep the existing
override. The chosen material is shared without changing its texture, emission or
other settings; the choice stays fixed for that instance. No signal connection
is needed, and do not connect `Paint` to this mesh. The geometry override takes
precedence over surface materials. Random selection runs only in the game;
the editor continues to show the authored override.

The default paint glows at 0.3 and the body uses render layers 1 and 2 (Cars).
The four emissive lenses are ordinary mesh children: `HeadlightLeft`,
`HeadlightRight`, `TailLightLeft` and `TailLightRight`. Move each one directly
in the 3D editor. Their BoxMesh geometry and standard emission materials are
scene resources; front glow defaults to 4, rear glow to 3. Make a mesh or
material unique before editing only one lamp's shape or appearance.

`Headlight/Beam` is an authored SpotLight3D. Move the `Headlight` mount or edit
the Beam's transform, colour, energy, range and angle directly. These transforms
affect only the beam; the four lenses have independent placements. Hide any lamp
or the beam to disable it. No lamp children are generated at runtime for cars.

Car lighting is now authored entirely in this scene; the legacy
`traffic_headlights.tres` no longer controls it. The bike also uses native beam and lens nodes in
`bike.tscn`; see the [headlight tuning instructions](driving.md#tuning) in the driving guide.
Keep traffic on its existing layers 1 and 2 so it casts shadows in the bike's beam, which excludes only
layer 3 (`Player`) from its shadow caster mask.

## Lines

The car is drawn with ink lines: an outline along its silhouette and inner lines
where the body folds or steps. They come from `car_lines_mat.tres`
(`content/driving/materials/`), set as **Geometry > Material Overlay** on
`SM_Veh_Future_01` and `SM_Veh_Future_01SteeringW`. An overlay is drawn on top
of whatever material the mesh has, so the palette materials keep their textures,
emission and normal maps, and any material added to `Materials` gets lines too.
A replacement body mesh needs the same Material Overlay. The glass has none.

Tune all cars at once in the material's **Shader Parameters**:

| Parameter | Default | Effect |
| --- | --- | --- |
| `line_color` | near-black | Colour of the lines; its alpha is how opaque they are. |
| `line_width` | 2 | Width in screen pixels; 0 hides the lines. |
| `depth_threshold` | 0.02 | How far behind the surface something must be to outline it, as a share of the distance. Lower draws more steps. |
| `crease_angle` | 30 | How sharply, in degrees, the body must fold to draw an inner line. Lower draws more of the low-poly facets. |

The lines are found on screen from the depth buffer (`src/driving/nodes/car_lines.gdshader`),
so they follow the mesh's geometry, never its normal map, and stay the same width
at any distance. The outline is drawn just inside the silhouette. The material's
render priority (−1) draws the lines before the windscreen, so the glass tints
the lines behind it. The lines need the Forward+ or Mobile renderer.
