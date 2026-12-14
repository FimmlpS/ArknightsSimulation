using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Models;
using ArknightsSimulation.Scripts.Encounters.Act2;
using ArknightsSimulation.Scripts.Encounters.Act3;

namespace ArknightsSimulation.Scripts.Simulation;

public static class SimulationVictoryTransition
{
    private static ColorRect? _overlay;
    private static ShaderMaterial? _material;
    private static bool _revealing;
    private static int _generation;

    /// <summary>
    /// Wait after the boss dies, derived from the extracted Spine Die clip length
    /// (plus a short tail so the death VFX fade can finish).
    /// </summary>
    public static float DeathWaitSeconds(EncounterModel? encounter)
    {
        // Die clip length + short VFX tail, reduced by 25% overall.
        return encounter switch
        {
            WillOfSamiEncounter => (1.1f + 0.8f) * 0.75f,
            WoodCrackEncounter => (1.0f + 0.8f) * 0.75f,
            CressonEncounter => (6.0f + 1.0f) * 0.75f,
            EmpgrdEncounter => (2.5f + 0.8f) * 0.75f,
            DsbishEncounter => (2.13f + 0.8f) * 0.75f,
            SmephiEncounter => (4.0f + 0.8f) * 0.75f,
            _ => 0.0f
        };
    }

    public static async Task BeginAfterDeathDelay(EncounterModel? encounter)
    {
        var generation = ++_generation;
        var delay = DeathWaitSeconds(encounter);
        if (delay > 0.0f && NGame.Instance != null)
        {
            var tree = NGame.Instance.GetTree();
            if (tree != null)
            {
                await NGame.Instance.ToSignal(tree.CreateTimer(delay), SceneTreeTimer.SignalName.Timeout);
            }
        }
        if (generation != _generation || NGame.Instance == null)
        {
            return;
        }
        Begin();
    }

    /// <summary>
    /// Death wait, then transition cover wait: the caller switches rooms only
    /// after the overlay has fully covered the screen. The new room's hub node
    /// keeps the cover briefly and then calls Reveal.
    /// </summary>
    public static async Task WaitDeathAndCover(EncounterModel? encounter)
    {
        var delay = DeathWaitSeconds(encounter);
        if (delay > 0.0f && NGame.Instance != null)
        {
            var tree = NGame.Instance.GetTree();
            if (tree != null)
            {
                await NGame.Instance.ToSignal(tree.CreateTimer(delay), SceneTreeTimer.SignalName.Timeout);
            }
        }
        if (NGame.Instance == null)
        {
            return;
        }
        Begin();
        var coverTree = NGame.Instance.GetTree();
        if (coverTree != null)
        {
            // Begin(): 0.07s delay + 0.65s reveal; 0.80s leaves the full cover on.
            await NGame.Instance.ToSignal(coverTree.CreateTimer(0.80), SceneTreeTimer.SignalName.Timeout);
        }
    }

    public static bool Active => _overlay != null && GodotObject.IsInstanceValid(_overlay);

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
        _revealing = false;
        _generation++;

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
                    float flicker = 0.8 + 0.2 * sin(TIME * 16.0 + hash(cell) * 6.2831);

                    vec2 screen = SCREEN_UV - 0.5;
                    screen.x *= 1.7778;
                    float r = length(screen);
                    float ringRadius = mix(0.05, 0.78, reveal);
                    float ring = smoothstep(0.035, 0.0, abs(r - ringRadius)) * (1.0 - reveal * 0.55);

                    vec3 dark = vec3(0.09, 0.06, 0.03);
                    vec3 edge = vec3(0.7, 0.52, 0.22) * flicker;
                    vec3 color = mix(dark, edge, (1.0 - gone) * 0.22);
                    color += vec3(0.8, 0.6, 0.3) * ring * 0.55;
                    color = mix(color, vec3(0.85, 0.78, 0.62), flash);
                    float alpha = max(square * 0.98, ring * 0.5);
                    COLOR = vec4(color, alpha);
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
        tween.TweenProperty(_material, "shader_parameter/reveal", 1.15f, 0.65)
            .SetDelay(0.07).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(_material, "shader_parameter/flash", 0f, 0.55)
            .SetDelay(0.15).SetEase(Tween.EaseType.Out);

        var timer = _overlay.GetTree().CreateTimer(5.0);
        timer.Timeout += () => _ = Reveal(1.5f);
    }

    public static async Task Reveal(float time = 1.5f)
    {
        if (_revealing || _overlay == null || !GodotObject.IsInstanceValid(_overlay) || _material == null)
        {
            return;
        }
        _revealing = true;

        var tween = _overlay.CreateTween();
        tween.TweenProperty(_material, "shader_parameter/progress", 1f, time)
            .SetEase(Tween.EaseType.InOut).SetTrans(Tween.TransitionType.Quad);
        await _overlay.ToSignal(tween, Tween.SignalName.Finished);

        _overlay.QueueFree();
        _overlay = null;
        _material = null;
        _revealing = false;
    }
}
