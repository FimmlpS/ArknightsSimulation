using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Runs;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>
/// Self-contained transition overlay. Avoids NTransition's preload/material assumptions and
/// draws the Closure command-center silhouette mask over a black screen.
/// </summary>
public static class SimulationTransition
{
    public const string MaterialPath =
        "res://ArknightsSimulation/materials/transitions/closure_transition_mat.tres";

    private static ColorRect? _overlay;
    private static Shader? _shader;
    private static Texture2D? _texture;

    public static bool Active { get; set; }

    private const float StartScale = 3.2f;
    private const float EndScale = 0.65f;

    public static void Preload()
    {
        _shader ??= BuildShader();
        _texture ??= ResourceLoader.Load<Texture2D>(
            "res://ArknightsSimulation/images/ui/closure_transition.png");
    }

    private static Shader BuildShader()
    {
        return new Shader
        {
            Code = """
                shader_type canvas_item;
                uniform sampler2D transitionTex;
                uniform float threshold : hint_range(0.0, 1.0) = 0.0;
                uniform float blur : hint_range(0.0, 1.0) = 0.0;
                uniform float zoom : hint_range(0.25, 4.0) = 1.0;

                void fragment() {
                    vec2 uv = (UV - 0.5) / zoom + 0.5;
                    vec2 texel = SCREEN_PIXEL_SIZE * (blur * 34.0) / zoom;
                    float sum = 0.0;
                    float wsum = 0.0;
                    for (int y = -1; y <= 1; y++) {
                        for (int x = -1; x <= 1; x++) {
                            float w = 1.0 / (1.0 + float(x * x + y * y));
                            sum += texture(transitionTex, uv + vec2(float(x), float(y)) * texel).r * w;
                            wsum += w;
                        }
                    }
                    float falloff = 1.0 - sum / wsum;
                    float remap = mix(-0.1, 1.1, threshold);
                    float mask = step(falloff, remap);
                    COLOR = vec4(0.0, 0.0, 0.0, mask);
                }
                """
        };
    }

    public static async Task FadeOut(float time = 0.55f)
    {
        var overlay = EnsureOverlay();
        if (overlay == null)
        {
            return;
        }

        overlay.Visible = true;
        overlay.Modulate = Colors.White;
        if (overlay.Material is ShaderMaterial material)
        {
            material.SetShaderParameter("threshold", 0f);
            material.SetShaderParameter("blur", 1f);
            material.SetShaderParameter("zoom", StartScale);
            overlay.Scale = Vector2.One;
            var tween = overlay.CreateTween().SetParallel();
            tween.TweenProperty(material, "shader_parameter/threshold", 1f, time)
                .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(material, "shader_parameter/blur", 0f, time * 0.85f)
                .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Sine);
            tween.TweenProperty(material, "shader_parameter/zoom", EndScale, time)
                .SetEase(Tween.EaseType.In).SetTrans(Tween.TransitionType.Quad);
            await overlay.ToSignal(tween, Tween.SignalName.Finished);
        }
        else
        {
            overlay.Modulate = new Color(1, 1, 1, 0);
            var tween = overlay.CreateTween();
            tween.TweenProperty(overlay, "modulate:a", 1f, time);
            await overlay.ToSignal(tween, Tween.SignalName.Finished);
        }
    }

    public static async Task FadeIn(float time = 0.6f)
    {
        var overlay = _overlay;
        if (overlay == null || !GodotObject.IsInstanceValid(overlay))
        {
            Active = false;
            return;
        }

        if (overlay.Material is ShaderMaterial material)
        {
            material.SetShaderParameter("threshold", 1f);
            material.SetShaderParameter("blur", 0f);
            material.SetShaderParameter("zoom", EndScale);
            overlay.Modulate = Colors.White;
            overlay.Scale = Vector2.One;
            var tween = overlay.CreateTween().SetParallel();
            tween.TweenProperty(material, "shader_parameter/threshold", 0f, time)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(material, "shader_parameter/blur", 0.7f, time)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Sine);
            tween.TweenProperty(material, "shader_parameter/zoom", StartScale, time)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
            tween.TweenProperty(overlay, "modulate:a", 0f, Math.Max(0.18f, time * 0.3f))
                .SetDelay(time * 0.7f).SetEase(Tween.EaseType.Out);
            await overlay.ToSignal(tween, Tween.SignalName.Finished);
        }
        else
        {
            var tween = overlay.CreateTween();
            tween.TweenProperty(overlay, "modulate:a", 0f, time);
            await overlay.ToSignal(tween, Tween.SignalName.Finished);
        }

        overlay.QueueFree();
        _overlay = null;
        Active = false;
    }

    private static ColorRect? EnsureOverlay()
    {
        if (_overlay != null && GodotObject.IsInstanceValid(_overlay))
        {
            return _overlay;
        }
        if (NGame.Instance == null)
        {
            return null;
        }

        Preload();
        var shader = _shader;
        var texture = _texture;
        ShaderMaterial? material = null;
        if (shader != null && texture != null)
        {
            material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("transitionTex", texture);
            material.SetShaderParameter("threshold", 0f);
            material.SetShaderParameter("blur", 0f);
            material.SetShaderParameter("zoom", 1f);
        }

        var overlay = new ColorRect
        {
            Color = Colors.Black,
            MouseFilter = Control.MouseFilterEnum.Stop,
            ZIndex = 1000
        };
        if (material != null)
        {
            overlay.Material = material;
        }
        NGame.Instance.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        overlay.Size = NGame.Instance.GetViewport().GetVisibleRect().Size;
        _overlay = overlay;
        return overlay;
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.FadeOut))]
internal static class SimulationFadeOutPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ref Task __result)
    {
        if (!SimulationTransition.Active)
        {
            return true;
        }
        __result = SimulationTransition.FadeOut();
        return false;
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.FadeIn))]
internal static class SimulationFadeInPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ref Task __result)
    {
        if (!SimulationTransition.Active)
        {
            return true;
        }
        __result = SimulationTransition.FadeIn();
        return false;
    }
}
