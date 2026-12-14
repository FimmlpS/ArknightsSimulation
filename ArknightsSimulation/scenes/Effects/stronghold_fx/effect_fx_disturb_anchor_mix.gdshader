// Torappu "Disturb Anchor" — mix.
// Port of Stronghold-Protocol render/vfx/glsl.js FAMILIES.disturbAnchor:
//   d1 = disturTex(uv + tween.zw).r - (_AnchorU, _AnchorV)
//   d2 = optional disturTex_02 - anchor_02
//   uv = uv + d1 * (_IntensityU,_IntensityV) + d2 * (_IntensityU_02,_IntensityV_02)
//   c  = mainTex(uv + tween.xy) * _MainColor * vertexColor * 2
shader_type canvas_item;
render_mode blend_mix, unshaded;

uniform sampler2D tex : source_color, repeat_disable, filter_linear;
uniform sampler2D distur_tex : repeat_enable, filter_linear;
uniform sampler2D distur_tex_02 : repeat_enable, filter_linear;
uniform sampler2D weight_tex : repeat_disable, filter_linear;
uniform sampler2D dissolve_tex : repeat_enable, filter_linear;

uniform vec4 main_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 distur_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 distur_st_02 = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 weight_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 dissolve_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 main_color = vec4(0.5, 0.5, 0.5, 0.5);
uniform vec4 uv_tween = vec4(0.0);

uniform float main_color_a_ctrl = 0.0;
uniform float weight_scale = 1.0;
uniform float intensity_u = 0.0;
uniform float intensity_v = 0.0;
uniform float anchor_u = 0.5;
uniform float anchor_v = 0.5;
uniform float toggle_disturb2 = 0.0;
uniform float intensity_u_02 = 0.0;
uniform float intensity_v_02 = 0.0;
uniform float anchor_u_02 = 0.5;
uniform float anchor_v_02 = 0.5;
uniform float toggle_dissolve = 0.0;
uniform float amount = 0.5;
uniform float border = 0.1;
uniform float has_weight = 0.0;
uniform float has_dissolve = 0.0;

vec2 st(vec2 uv, vec4 s) { return uv * s.xy + s.zw; }

float round_even(float x) {
	float f = floor(x);
	float r = x - f;
	if (r < 0.5) return f;
	if (r > 0.5) return f + 1.0;
	return mod(f, 2.0) == 0.0 ? f : f + 1.0;
}

float dissolve_mask(float d, float amt, float b) {
	float r = 1.0 - round_even(amt + 0.5);
	return clamp((d - amt + b * r) / max(b, 1e-4), 0.0, 1.0);
}

void fragment() {
	vec4 tw = fract(TIME * uv_tween);
	float n1 = texture(distur_tex, st(UV, distur_st) + tw.zw).r;
	vec2 d1 = vec2(n1) - vec2(anchor_u, anchor_v);
	vec2 d2 = vec2(0.0);
	if (toggle_disturb2 > 0.5) {
		float n2 = texture(distur_tex_02, st(UV, distur_st_02) + tw.zw).r;
		d2 = vec2(n2) - vec2(anchor_u_02, anchor_v_02);
	}
	if (has_weight > 0.5) {
		vec2 w = texture(weight_tex, st(UV, weight_st)).rg * weight_scale;
		d1 *= w;
		d2 *= w;
	}
	vec2 uv = UV + d1 * vec2(intensity_u, intensity_v) + d2 * vec2(intensity_u_02, intensity_v_02);
	vec4 c = texture(tex, st(uv, main_st) + tw.xy) * main_color * COLOR * 2.0;
	float boost = 1.0 + main_color_a_ctrl * (main_color.a - 1.0);
	c.a *= boost;
	c.rgb *= boost;
	if (toggle_dissolve > 0.5 && has_dissolve > 0.5) {
		float dv = texture(dissolve_tex, st(uv, dissolve_st)).r;
		c.a = clamp(c.a * dissolve_mask(dv, amount, border), 0.0, 1.0);
	}
	COLOR = vec4(c.rgb, clamp(c.a, 0.0, 1.0));
}
