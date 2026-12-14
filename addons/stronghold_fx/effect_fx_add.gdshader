// Torappu particles "basic" family (Additive / AlphaBlend) — additive.
// Port of Stronghold-Protocol render/vfx/glsl.js FAMILIES.basic:
//   c = texture(MainTex, st(uv)) * 2 * vertexColor * tint
shader_type canvas_item;
render_mode blend_add, unshaded;

uniform sampler2D tex : source_color, repeat_enable, filter_linear;
uniform vec4 main_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec2 main_speed = vec2(0.0);
uniform vec4 tint = vec4(1.0);
uniform int channel = 0;

vec4 chan4(vec4 c, int ch) {
	if (ch == 1) return c.rrrr;
	if (ch == 2) return c.gggg;
	if (ch == 3) return c.bbbb;
	if (ch == 4) return c.aaaa;
	return c;
}

void fragment() {
	vec2 uv = UV * main_st.xy + main_st.zw + fract(TIME * main_speed);
	vec4 c = chan4(texture(tex, uv), channel) * 2.0 * COLOR * tint;
	COLOR = vec4(c.rgb, clamp(c.a, 0.0, 1.0));
}
