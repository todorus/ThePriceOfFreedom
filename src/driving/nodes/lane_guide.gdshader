// The chevrons that show the way before a split. Every vertex carries the path distance of its chevron in UV.x, so a
// whole chevron's fill takes one colour. A pulse runs through the fill along the rows towards the split, as
// LaneGuide.Pulse works it out: a crest every wave_length metres, passing every chevron once a period. With no wave
// length every chevron pulses together. The fill runs from low_color to high_color and back; each colour's alpha is how
// opaque it is. The outline, outline_width metres wide, stays outline_color: UV.y holds how far the fragment is from
// its arm's tail end, UV2 how far from its front and back edges, in metres (LaneGuide.Chevrons, ChevronEdges).
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec4 low_color : source_color = vec4(0.1, 0.6, 0.35, 0.15);
uniform vec4 high_color : source_color = vec4(0.3, 1.0, 0.6, 0.9);
uniform vec4 outline_color : source_color = vec4(0.3, 1.0, 0.6, 0.9);
uniform float outline_width : hint_range(0.0, 1.0) = 0.15;

// How bright the colours shine; above 1 the scene's glow blooms them.
uniform float energy : hint_range(0.0, 16.0) = 1.5;

uniform float period : hint_range(0.05, 10.0) = 0.8;
uniform float wave_length : hint_range(0.0, 500.0) = 48.0;

void fragment() {
	float wave = wave_length > 0.0 ? UV.x / wave_length : 0.0;
	float pulse = 0.5 + 0.5 * sin(TAU * (TIME / period - wave));
	vec4 fill = mix(low_color, high_color, pulse);

	// How far the fragment is from the outline's inner side, smoothed over a pixel so the line does not shimmer.
	float edge = min(UV.y, min(UV2.x, UV2.y));
	float blur = fwidth(edge);
	float outline = outline_width > 0.0 ? 1.0 - smoothstep(outline_width - blur, outline_width + blur, edge) : 0.0;

	vec4 color = mix(fill, outline_color, outline);
	ALBEDO = color.rgb * energy;
	ALPHA = color.a;
}
