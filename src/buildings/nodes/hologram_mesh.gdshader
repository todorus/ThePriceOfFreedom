shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform vec4 fill_color : source_color = vec4(0.1, 0.8, 1.0, 0.12);
// Appearance contract read by CustomBuildingNode for the shared depth/normal outline pass.
uniform vec4 outline_color : source_color = vec4(0.3, 0.95, 1.0, 0.6);
uniform vec4 highlight_fill_color : source_color = vec4(1.0, 0.15, 0.75, 0.12);
uniform vec4 highlight_outline_color : source_color = vec4(1.0, 0.15, 0.75, 0.6);
uniform float highlight_amount : hint_range(0.0, 1.0) = 0.0;
uniform float outline_width : hint_range(0.0, 8.0) = 1.25;
uniform float outline_energy : hint_range(0.0, 8.0) = 1.0;

void fragment() {
    vec4 fill = mix(fill_color, highlight_fill_color, clamp(highlight_amount, 0.0, 1.0));
    ALBEDO = fill.rgb;
    ALPHA = fill.a;
}
