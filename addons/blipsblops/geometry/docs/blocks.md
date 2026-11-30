# Blocks

Upright boxes standing on turned rectangles, such as the city map's buildings and the towers along the drive's
highway. The shapes are pure geometry (`models/`); drawing them is a node of its own (`nodes/`), so whatever lays the
blocks out never draws them, and the same drawer serves every look.

| Part | Does |
| --- | --- |
| `OrientedRectangle` | A rectangle on a plane turned by an angle: corners, overlap with a gap, distance to a segment, growing one side, scaling. |
| `Segment` | Distance from a point to a segment. |
| `Block` | A box standing on an `OrientedRectangle`, from `Bottom` to `Top`. |
| `BlocksDto` | Carries a list of blocks through a signal, from the node that lays them out to the drawer. |
| `BlocksNode` | Draws every block it is handed as an instance of one unit box, in its `Material`. |

## Drawing

`BlocksNode` draws the blocks in `MultiMesh`es of one unit box, each instance turned, scaled and stood on its block.
With a `ChunkSize` it draws a square of the ground that wide at a time: one draw call each, culled off screen. At 0 it
draws every block as one object, which is what see-through blocks need to sort as one against the rest of the scene.
Every block takes `Material` as its material override; a shader that knows the shape is a unit box, such as the city's
`hologram_cuboid.gdshader`, can work out each fragment's place on it. `Layers` sets the render layers and `CastShadow`
whether they cast shadows. It is `[Tool]`, so it draws in the editor too.

## Hookup

1. Add `Blocks` (`Node3D`, `addons/blipsblops/geometry/nodes/BlocksNode.cs`) at the origin of the space the blocks are
   laid out in, usually as a child of the node that lays them out. Set its `Material`.
2. Connect the layout's signal carrying a `BlocksDto` to `Blocks.OnBlocks`.
