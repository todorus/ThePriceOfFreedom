shader_type spatial;
render_mode unshaded, fog_disabled, cull_disabled;
uniform vec3 identity_code;
void fragment() {
    ALBEDO = identity_code;
    ROUGHNESS = 1.0;
}
