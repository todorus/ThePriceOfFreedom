shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, depth_test_disabled, cull_disabled, fog_disabled, shadows_disabled;
uniform float line_opacity = 1.0;
uniform vec3 capture_camera_position;
uniform vec3 capture_camera_backward;
uniform sampler2D line_texture : filter_nearest, repeat_disable;
uniform sampler2D surface_depth : filter_nearest, repeat_disable;
uniform sampler2D scene_depth : hint_depth_texture, filter_nearest, repeat_disable;
// Establish the viewport render dependency so capture + compute finish before this material is drawn.
uniform sampler2D capture_dependency : filter_nearest, repeat_disable;
void vertex() { POSITION = vec4(VERTEX.xy, 1.0, 1.0); }
void fragment() {
    // Other editor panes (or secondary cameras in the same world) retain fill until they own a capture.
    if (distance(CAMERA_POSITION_WORLD, capture_camera_position) > 0.001 ||
        dot(normalize(INV_VIEW_MATRIX[2].xyz), capture_camera_backward) < 0.9999) discard;
    vec4 line = texture(line_texture, SCREEN_UV);
    float custom_depth = texture(surface_depth, SCREEN_UV).r;
    float opaque_depth = texture(scene_depth, SCREEN_UV).r;
    if (custom_depth < opaque_depth - 0.000001 || line.a <= 0.0) discard;
    ALBEDO = line.rgb;
    ALPHA = line.a * line_opacity * step(0.0, texture(capture_dependency, SCREEN_UV).a);
}
