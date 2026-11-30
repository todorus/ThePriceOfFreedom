// A holographic block: a see-through fill with glowing edges, for a unit box (BoxMesh of size 1) that the instance
// transform scales to the block's size. Both are drawn by the faces alone: knowing the shape is a box, every
// fragment works out how far it is from the nearest edge of its face, so no line geometry is needed and the edges
// stay as wide, in pixels, at any zoom. Back faces are drawn too, so the edges behind show through the fill.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

// The faces' colour; its alpha sets how see-through they are.
uniform vec4 fill_color : source_color = vec4(0.35, 0.3, 0.9, 0.12);
// The edges' colour; its alpha sets how see-through they are.
uniform vec4 outline_color : source_color = vec4(0.55, 0.5, 1.0, 0.6);
// How wide the edges are, in pixels.
uniform float outline_width : hint_range(0.0, 8.0) = 1.25;
// How brightly the edges glow; above 1 they bloom with the environment's glow.
uniform float outline_energy : hint_range(0.0, 8.0) = 1.0;

// Where the fragment lies on the unit box, from -0.5 to 0.5 on every axis.
varying vec3 box_position;
// The box's size in the world: the scale of the instance and everything above it.
varying vec3 box_size;

void vertex() {
	box_position = VERTEX;
	box_size = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz));
}

void fragment() {
	// How far the fragment is from the faces square to each axis, in world units. On a face, one of them is 0, and
	// the nearest edge of that face is the next smallest.
	vec3 to_faces = (0.5 - abs(box_position)) * box_size;
	float nearest = min(to_faces.x, min(to_faces.y, to_faces.z));
	float farthest = max(to_faces.x, max(to_faces.y, to_faces.z));
	float to_edge = to_faces.x + to_faces.y + to_faces.z - nearest - farthest;

	// In pixels, softened by a pixel so the edges do not flicker.
	float pixels = to_edge / max(fwidth(to_edge), 1e-6);
	float edge = 1.0 - smoothstep(outline_width - 0.5, outline_width + 0.5, pixels);

	ALBEDO = mix(fill_color.rgb, outline_color.rgb * outline_energy, edge);
	ALPHA = mix(fill_color.a, outline_color.a, edge);
}
