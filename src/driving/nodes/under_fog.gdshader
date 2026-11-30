// The fog the highway hangs over, glowing from the city below it. A fog shader for a FogVolume: everything is worked
// out in world space, so the volume can follow the camera without the fog sliding along with it.
shader_type fog;

// Where the fog starts, as a height in the world (the road is at 0), and how far down it takes to thicken fully.
uniform float fog_top = -5.0;
uniform float fade : hint_range(0.1, 100.0) = 25.0;

// How dense the fog is just under its top, and how much denser every metre further down.
uniform float density : hint_range(0.0, 2.0) = 0.012;
uniform float thickening : hint_range(0.0, 0.2) = 0.05;

// The colour light scattering in the fog takes.
uniform vec4 albedo : source_color = vec4(0.3, 0.3, 0.45, 1.0);

// The city's glow from below: its colour just under the top, its colour deep down, how deep the second is reached,
// and how bright it is. Above 1 the scene's glow blooms it.
uniform vec4 glow_color : source_color = vec4(0.6, 0.12, 0.6, 1.0);
uniform vec4 deep_glow_color : source_color = vec4(1.0, 0.55, 0.2, 1.0);
uniform float glow_depth : hint_range(1.0, 300.0) = 90.0;
uniform float glow_energy : hint_range(0.0, 16.0) = 0.6;

// Wisps: a seamless 3D noise, how large its features are, how much it breaks the fog up, and how it drifts, in metres
// per second.
uniform sampler3D noise : repeat_enable, filter_linear;
uniform float noise_size : hint_range(1.0, 500.0) = 70.0;
uniform float wispiness : hint_range(0.0, 1.0) = 0.8;
uniform vec3 drift = vec3(2.0, 0.4, 1.0);

void fog() {
	float below = fog_top - WORLD_POSITION.y;
	float thick = smoothstep(0.0, fade, below);

	float n = texture(noise, (WORLD_POSITION + drift * TIME) / noise_size).r;
	float wisps = mix(1.0, smoothstep(0.2, 0.8, n) * 1.8, wispiness);

	DENSITY = density * thick * (1.0 + thickening * max(below, 0.0)) * wisps;
	ALBEDO = albedo.rgb;

	float deep = clamp(below / glow_depth, 0.0, 1.0);
	EMISSION = mix(glow_color.rgb, deep_glow_color.rgb, deep) * glow_energy * mix(0.05, 1.0, deep * deep);
}
