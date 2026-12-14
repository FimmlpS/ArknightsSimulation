// Torappu "Disturb Origin" — mix.
// Port of Stronghold-Protocol render/vfx/glsl.js FAMILIES.disturbOrigin:
//   uv = (uv + n * (IntensityU, IntensityV)) * MainTex_ST
//   c  = mainTex(uv) * MainColor * vertexColor * MainColor.a * 2
// The disturb texture is a flow map; its red channel pushes the main UV.
shader_type canvas_item;
render_mode blend_mix, unshaded;

uniform sampler2D tex : source_color, repeat_disable, filter_linear;
uniform sampler2D distur_tex : source_color, repeat_enable, filter_linear;
uniform vec4 main_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 distur_st = vec4(1.0, 1.0, 0.0, 0.0);
uniform vec4 main_color = vec4(0.5, 0.5, 0.5, 0.5);
uniform float intensity_u = 0.0;
uniform float intensity_v = 0.0;
// The source origin materials carry no speed property; a slow flow-map
// scroll keeps the water/fire wing interior moving instead of frozen.
uniform vec2 flow_speed = vec2(0.06, 0.035);

vec2 st(vec2 uv, vec4 s) { return uv * s.xy + s.zw; }

void fragment() {
	float n = texture(distur_tex, st(UV, distur_st) + fract(TIME * flow_speed)).r;
	vec2 uv = st(UV + n * vec2(intensity_u, intensity_v), main_st);
	vec4 c = texture(tex, uv) * main_color * COLOR * main_color.a * 2.0;
	COLOR = vec4(c.rgb, clamp(c.a, 0.0, 1.0));
}
