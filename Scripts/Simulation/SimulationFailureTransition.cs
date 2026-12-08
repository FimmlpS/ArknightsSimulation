using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace ArknightsSimulation.Scripts.Simulation;

public static class SimulationFailureTransition
{
    private static ColorRect? _overlay;
    private static ShaderMaterial? _material;

    public static void Begin()
    {
        if (NGame.Instance == null)
        {
            return;
        }
        if (_overlay != null && GodotObject.IsInstanceValid(_overlay))
        {
            _overlay.QueueFree();
        }

        var shader = new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform float reveal : hint_range(0.0, 1.0) = 0.0;
                uniform float progress : hint_range(0.0, 1.0) = 0.0;
                uniform float flash : hint_range(0.0, 1.0) = 1.0;
                uniform vec2 grid = vec2(48.0, 27.0);

                float hash(vec2 p) {
                    return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
                }

                void fragment() {
                    vec2 cell = floor(SCREEN_UV * grid);
                    vec2 local = fract(SCREEN_UV * grid) - 0.5;
                    vec2 center = (grid - 1.0) * 0.5;
                    float radius = length(center);
                    float order = length(cell - center) / radius;
                    order = clamp(order * 0.95 + hash(cell) * 0.05, 0.0, 1.0);

                    float appear = smoothstep(order - 0.08, order + 0.16, reveal);
                    float gone = smoothstep(order - 0.06, order + 0.14, progress);
                    float shrink = appear * (1.0 - gone) * 0.5;
                    float d = max(abs(local.x), abs(local.y));
                    float square = 1.0 - smoothstep(shrink - 0.02, shrink + 0.02, d);
                    float flicker = 0.78 + 0.22 * sin(TIME * 18.0 + hash(cell) * 6.2831);

                    vec3 dark = vec3(0.02, 0.05, 0.06);
                    vec3 edge = vec3(0.12, 0.42, 0.48) * flicker;
                    vec3 color = mix(dark, edge, (1.0 - gone) * 0.18);
                    color = mix(color, vec3(0.55, 0.75, 0.8), flash);
                    COLOR = vec4(color, square * 0.98);
                }
                """
        };
        _material = new ShaderMaterial { Shader = shader };
        _material.SetShaderParameter("reveal", 0f);
        _material.SetShaderParameter("progress", 0f);
        _material.SetShaderParameter("flash", 0.5f);

        _overlay = new ColorRect
        {
            Color = Colors.White,
            MouseFilter = Control.MouseFilterEnum.Stop,
            ZIndex = 2000,
            Material = _material
        };
        NGame.Instance.AddChild(_overlay);
        _overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var tween = _overlay.CreateTween().SetParallel();
        tween.TweenProperty(_material, "shader_parameter/reveal", 1f, 0.65)
            .SetDelay(0.07).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_material, "shader_parameter/flash", 0f, 0.55)
            .SetDelay(0.15).SetEase(Tween.EaseType.Out);
    }

    public static async Task Reveal(float time = 1.5f)
    {
        if (_overlay == null || !GodotObject.IsInstanceValid(_overlay) || _material == null)
        {
            return;
        }

        var tween = _overlay.CreateTween();
        tween.TweenProperty(_material, "shader_parameter/progress", 1f, time)
            .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
        await _overlay.ToSignal(tween, Tween.SignalName.Finished);

        _overlay.QueueFree();
        _overlay = null;
        _material = null;
    }
}
