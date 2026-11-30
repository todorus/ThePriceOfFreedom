// Streaks what is already on screen behind its motion. The world moves along `flow` on screen, so every pixel averages
// taps from itself back along `flow` over a line `strength` long (a share of the screen's width), each weighing less the
// further back it is. A thing keeps a sharp leading edge and leaves a tail fading out behind it, where it came from,
// which reads as speed in one direction. Where `mask` is set (the player) the pixel is left sharp, and taps that land on
// it are left out, so the player's colour never smears into the road around it. At strength 0 it is a plain copy.
shader_type canvas_item;

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_linear;
// Where the player is, in its alpha, covering the same view as the screen. Without one, nothing is kept sharp.
uniform sampler2D mask : hint_default_transparent, repeat_disable, filter_linear;

// How long the streak is, as a share of the screen's width.
uniform float strength : hint_range(0.0, 1.0) = 0.0;
// The direction, on screen, the world moves in (screen down is +y). The driving camera sets it.
uniform vec2 flow = vec2(-1.0, 0.0);
// How quickly the tail fades: 0 is even along its length, 1 fades linearly, higher gives a shorter, sharper tail.
uniform float falloff : hint_range(0.0, 8.0) = 1.0;
// How many taps make up the streak; more is smoother and heavier.
uniform int samples : hint_range(2, 64) = 12;

void fragment() {
	float len = length(flow);
	vec2 along = len > 0.0 ? flow / len : vec2(-1.0, 0.0);
	// A share of the width in both axes: scale the vertical part by width / height.
	vec2 span = along * vec2(1.0, SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x) * strength;
	int taps = max(samples, 2);
	vec3 original = texture(screen_texture, SCREEN_UV).rgb;
	vec3 sum = vec3(0.0);
	float total = 0.0;
	for (int i = 0; i < taps; i++) {
		// From the pixel itself (t = 0) back towards where the world came from; never quite 1, so every weight is > 0.
		float t = float(i) / float(taps);
		vec2 uv = SCREEN_UV + span * t;
		float weight = pow(1.0 - t, max(falloff, 0.0)) * (1.0 - texture(mask, uv).a);
		sum += texture(screen_texture, uv).rgb * weight;
		total += weight;
	}
	vec3 blurred = total > 1e-4 ? sum / total : original;
	COLOR = vec4(mix(blurred, original, texture(mask, SCREEN_UV).a), 1.0);
}
