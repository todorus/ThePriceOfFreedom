// Ink lines for a car, drawn as its mesh's Material Overlay so the car's own materials (textures, emission, normal map)
// stay untouched. The overlay redraws the car's visible surface and looks at the opaque depth buffer around each pixel:
// - Outlines and depth steps: a neighbour line_width pixels away that is farther than the surface would continue to by
//   more than depth_threshold (a share of the distance) puts a line here. Only the near side of a step draws, so a
//   silhouette is one line wide, inside the car's edge. The surface's own slope is taken from the opposite neighbour,
//   so a panel seen at a grazing angle does not draw.
// - Inner lines: where the surface folds by more than crease_angle degrees across the pixel. The faces' normals on
//   either side are rebuilt from the depth buffer, i.e. the mesh's geometry, so the materials' normal maps never make
//   lines.
// Needs the Forward+ or Mobile renderer (the depth texture).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled;

uniform vec4 line_color : source_color = vec4(0.02, 0.02, 0.03, 1.0);
// Line width in screen pixels, rounded to whole pixels; 0 hides the lines.
uniform float line_width : hint_range(0.0, 8.0, 1.0) = 2.0;
// How far behind the surface a neighbour must be to count as a step, as a share of the surface's distance.
uniform float depth_threshold : hint_range(0.0, 0.5, 0.001) = 0.02;
// How sharply, in degrees, the surface must fold to draw an inner line.
uniform float crease_angle : hint_range(0.0, 180.0, 0.5) = 30.0;

uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;

// View-space position of the opaque surface at a pixel. The sky (depth 0) is placed very far away.
vec3 surface(ivec2 pixel, ivec2 size, mat4 inv_projection) {
	pixel = clamp(pixel, ivec2(0), size - 1);
	float depth = texelFetch(depth_texture, pixel, 0).r;
	vec2 uv = (vec2(pixel) + 0.5) / vec2(size);
	vec4 view = inv_projection * vec4(uv * 2.0 - 1.0, depth, 1.0);
	if (abs(view.w) < 1e-6)
		return vec3(0.0, 0.0, -1e6);
	return view.xyz / view.w;
}

// 1 when the neighbour lies behind where the surface would continue (extrapolated from the opposite side).
float step_edge(float neighbour, float opposite, float centre) {
	float expected = max(centre, 2.0 * centre - opposite);
	return step(depth_threshold * centre, neighbour - expected);
}

// The surface's normal at a pixel, from its neighbours on one side along `along` and on both sides across it. Taking
// `along` from one side only keeps the normal on the face the pixel is on when a fold lies on the other side.
vec3 face_normal(ivec2 pixel, ivec2 along, ivec2 across, ivec2 size, mat4 inv_projection) {
	vec3 tangent = surface(pixel + along, size, inv_projection) - surface(pixel, size, inv_projection);
	vec3 bitangent = surface(pixel + across, size, inv_projection) - surface(pixel - across, size, inv_projection);
	return normalize(cross(tangent, bitangent));
}

void fragment() {
	int width = int(floor(line_width + 0.5));
	if (width <= 0)
		discard;
	// Creases draw on both sides of the fold, so half the reach gives them the same width as outlines.
	int half_width = max(1, int(floor(line_width * 0.5 + 0.5)));
	ivec2 size = textureSize(depth_texture, 0);
	ivec2 pixel = ivec2(FRAGCOORD.xy);
	float max_cosine = cos(radians(crease_angle));

	vec3 centre = surface(pixel, size, INV_PROJECTION_MATRIX);
	float z = -centre.z;
	float edge = 0.0;
	for (int axis = 0; axis < 2; axis++) {
		ivec2 along = axis == 0 ? ivec2(1, 0) : ivec2(0, 1);
		float before = -surface(pixel - along * width, size, INV_PROJECTION_MATRIX).z;
		float after = -surface(pixel + along * width, size, INV_PROJECTION_MATRIX).z;
		edge = max(edge, max(step_edge(before, after, z), step_edge(after, before, z)));

		// Each side's normal looks away from the centre, so a fold between them is not part of either.
		ivec2 across = ivec2(along.y, along.x);
		vec3 normal_before = face_normal(pixel - along * half_width, -along, across, size, INV_PROJECTION_MATRIX);
		vec3 normal_after = -face_normal(pixel + along * half_width, along, across, size, INV_PROJECTION_MATRIX);
		edge = max(edge, step(dot(normal_before, normal_after), max_cosine));
	}
	if (edge <= 0.0)
		discard;
	ALBEDO = line_color.rgb;
	ALPHA = line_color.a;
}
