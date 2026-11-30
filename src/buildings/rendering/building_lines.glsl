#[compute]
#version 450
layout(local_size_x = 8, local_size_y = 8, local_size_z = 1) in;
layout(set = 0, binding = 0) uniform sampler2D identities;
layout(set = 0, binding = 1) uniform sampler2D depths;
layout(set = 0, binding = 2) uniform sampler2D normals;
layout(rgba16f, set = 0, binding = 3) uniform writeonly image2D lines;
layout(r32f, set = 0, binding = 4) uniform writeonly image2D surface_depth;
struct Style { vec4 color; vec4 parameters; };
layout(std430, set = 0, binding = 5) readonly buffer Styles { Style styles[]; };
layout(push_constant, std430) uniform Params { mat4 inverse_projection; vec2 size; float depth_threshold; float normal_cosine; vec4 palette_info; } p;

vec3 position_at(ivec2 pixel, float depth) {
    vec4 v = p.inverse_projection * vec4((vec2(pixel) + 0.5) / p.size * 2.0 - 1.0, depth, 1.0);
    return v.xyz / v.w;
}
int identity_at(ivec2 pixel) {
    ivec3 code = ivec3(round(texelFetch(identities, pixel, 0).rgb * 255.0));
    return code.r + code.g * 256 + code.b * 65536;
}
void main() {
    ivec2 pixel = ivec2(gl_GlobalInvocationID.xy);
    if (any(greaterThanEqual(pixel, ivec2(p.size)))) return;
    float depth = texelFetch(depths, pixel, 0).r;
    imageStore(surface_depth, pixel, vec4(depth));
    vec4 result = vec4(0.0);
    int id = depth > 0.0 ? identity_at(pixel) : 0;
    if (id > 0 && id < p.palette_info.x) {
        Style style = styles[id];
        vec3 center = position_at(pixel, depth);
        vec3 normal = normalize(texelFetch(normals, pixel, 0).xyz * 2.0 - 1.0);
        float width = clamp(style.parameters.x, 0.0, 8.0);
        float edge = 0.0;
        // Lines grow inward from visible boundaries; hidden surfaces never contribute.
        int radius = int(ceil(width));
        for (int y = -radius; y <= radius; y++) for (int x = -radius; x <= radius; x++) {
            float distance = length(vec2(x, y));
            if (distance == 0.0 || distance > width + 0.5) continue;
            ivec2 q = pixel + ivec2(x, y);
            bool boundary = any(lessThan(q, ivec2(0))) || any(greaterThanEqual(q, ivec2(p.size)));
            if (!boundary) {
                float other_depth = texelFetch(depths, q, 0).r;
                boundary = other_depth == 0.0;
                if (!boundary) {
                    vec3 other = position_at(q, other_depth);
                    vec3 other_normal = normalize(texelFetch(normals, q, 0).xyz * 2.0 - 1.0);
                    // Distance from the center's tangent plane removes normal depth gradients on slopes.
                    float residual = abs(dot(normal, other - center)) / max(abs(center.z), 0.0001);
                    bool closer_side = center.z >= other.z - 0.0001;
                    boundary = closer_side && (identity_at(q) != id || residual > p.depth_threshold ||
                        dot(normal, other_normal) < p.normal_cosine);
                }
            }
            if (boundary) edge = max(edge, clamp(width + 0.5 - distance, 0.0, 1.0));
        }
        if (width > 0.0) result = vec4(style.color.rgb * style.parameters.y, style.color.a * edge);
    }
    imageStore(lines, pixel, result);
}
