// Torappu "Disturb(CustomData)" for CPU particles — mix.
// Port of Stronghold-Protocol render/vfx/glsl.js FAMILIES.disturbCd with the
// custom vertex streams:
//   CUSTOM0 = (Custom1.xy, Custom1.zw)   -> t0.xy, t1.xy
//   CUSTOM1 = (Custom2.xy, Custom2.zw)   -> t1.zw, t2.xy
// The CPU particle system writes the CustomDataModule values per particle.
shader_type canvas_item;
render_mode blend_mix, unshaded;

uniform sampler2D tex : source_color, repeat_enable, filter_linear;
uniform sampler2D dissolve_tex : repeat_enable, filter_linear;
uniform sampler2D disturb_tex : repeat_enable, filter_linear;
uniform sampler2D weight_tex : repeat_enable, filter_linear;
uniform sampler2D ram_tex : source_color, repeat_disable, filter_linear;

uniform vec4 main_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 dissolve_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 disturb_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 weight_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 ram_st = vec4(1.0, 1.0, 0.0, 0.0);

uniform vec4 main_color = vec4(0.5, 0.5, 0.5, 0.5);
uniform vec2 main_speed = vec2(0.0);
uniform vec2 dissolve_speed = vec2(0.0);
uniform vec2 disturb_speed = vec2(0.0);

uniform float opacity = 1.0;
uniform float amount = 0.0;
uniform float border = 0.1;
uniform float intensity_u = 0.0;
uniform float intensity_v = 0.0;
uniform float influence_dissolve_uv = 0.0;
uniform float influence_main_uv = 0.0;
uniform float disturb_scale = 1.0;
uniform float has_disturb = 1.0;
uniform float has_weight = 0.0;
uniform float has_dissolve = 0.0;
uniform float has_ram = 0.0;
uniform int main_channel = 0;
uniform int dissolve_channel = 0;
uniform int disturb_channel = 0;
uniform int ram_channel = 0;

varying vec2 v_t0;
varying vec4 v_t1;
varying vec4 v_t2;

void vertex() {
	v_t0 = CUSTOM0.xy;
	v_t1 = vec4(CUSTOM0.zw, CUSTOM1.xy);
	v_t2 = vec4(CUSTOM1.zw, 0.0, 0.0);
}

vec2 st(vec2 uv, vec4 s) { return uv * s.xy + s.zw; }

vec4 chan4(vec4 c, int ch) {
	if (ch == 1) return c.rrrr;
	if (ch == 2) return c.gggg;
	if (ch == 3) return c.bbbb;
	if (ch == 4) return c.aaaa;
	return c;
}

float chan1(vec4 c, int ch) {
	if (ch == 1) return c.g;
	if (ch == 2) return c.b;
	if (ch == 3) return c.a;
	return c.r;
}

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
	vec2 muv = st(UV, main_st) + v_t0 + fract(TIME * main_speed);
	vec2 duv = st(UV, dissolve_st) + v_t1.xy + fract(TIME * dissolve_speed);
	vec2 wuv = st(UV, weight_st);
	vec2 ruv = st(UV, ram_st);
	vec2 tuv = st(UV, disturb_st) + v_t2.xy + fract(TIME * disturb_speed);

	vec2 dist = vec2(0.0);
	if (has_disturb > 0.5) {
		float n = chan1(texture(disturb_tex, tuv), disturb_channel);
		float w = 1.0;
		if (has_weight > 0.5) w = texture(weight_tex, wuv).r;
		dist = (vec2(v_t1.w) + vec2(intensity_u, intensity_v)) * n * w;
	}

	vec2 muv2 = muv + dist * (has_ram > 0.5 ? influence_main_uv : disturb_scale);
	vec4 t = chan4(texture(tex, muv2), main_channel) * main_color * COLOR;
	if (has_ram > 0.5) t *= chan4(texture(ram_tex, ruv), ram_channel);
	float a = 2.0 * t.a * opacity;
	if (has_dissolve > 0.5) {
		float dv = chan1(texture(dissolve_tex, duv + influence_dissolve_uv * dist), dissolve_channel);
		a = clamp(dissolve_mask(dv, amount + v_t1.z, border) * a, 0.0, 1.0);
	}
	COLOR = vec4(t.rgb * 2.0, clamp(a, 0.0, 1.0));
}
