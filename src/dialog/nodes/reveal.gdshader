// Reveals a control from top to bottom: a soft edge sweeps down it as `edge` grows from 0 (hidden). The control is
// fully shown once `edge` reaches its height plus `softness`.
shader_type canvas_item;

// How far down the control the sweep has come, in pixels.
uniform float edge = 0.0;
// The height of the soft edge, in pixels.
uniform float softness = 48.0;

varying float local_y;

void vertex() {
	local_y = VERTEX.y;
}

void fragment() {
	COLOR.a *= clamp((edge - local_y) / softness, 0.0, 1.0);
}
