shader_type canvas_item;

// Flat white silhouette used as a hover outline for Spine sprites.
void fragment() {
    vec4 tex = texture(TEXTURE, UV);
    COLOR = vec4(1.0, 1.0, 1.0, tex.a * COLOR.a);
}
