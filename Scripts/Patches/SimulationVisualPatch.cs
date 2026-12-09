using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using ArknightsSimulation.Scripts.Encounters.Act2;
using ArknightsSimulation.Scripts.Encounters.Act3;
using ArknightsSimulation.Scripts.Monsters;
using ArknightsSimulation.Scripts.Monsters.Act2;
using ArknightsSimulation.Scripts.Monsters.Act3;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Patches;

[HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.AddCreature))]
internal static class SimulationCreatureVisualPatch
{
    [HarmonyPostfix]
    private static void Postfix(NCombatRoom __instance, Creature creature)
    {
        var encounter = creature.CombatState?.Encounter;
        if (encounter is not ISimulationEncounter)
        {
            return;
        }

        var node = __instance.GetCreatureNode(creature);
        if (node == null)
        {
            return;
        }

        var scale = encounter is CressonEncounter
            ? creature.Monster switch
            {
                Cresson => 0.6f,
                CressonNursery => 0.4f,
                _ => 0.75f
            }
            : creature.Monster is WillOfSamiMonster
                ? 1.5f
                : 0.75f;
        node.SetDefaultScaleTo(scale, 0.01f);

        if (!creature.IsMonster || creature.IsPet)
        {
            return;
        }

        var body = node.Visuals.GetCurrentBody();
        if (body != null)
        {
            body.Scale = new Vector2(-Math.Abs(body.Scale.X), body.Scale.Y);
        }

        if (encounter is CressonEncounter)
        {
            if (creature.Monster is Cresson cresson)
            {
                CressonFormation.Position(creature, cresson.GridCell);
                AddEyeGlow(node);
            }
            else if (creature.Monster is CressonNursery nursery)
            {
                var cell = nursery.GridCell >= 0 ? nursery.GridCell : CressonFormation.CenterCell;
                CressonFormation.Position(creature, cell);
            }
            return;
        }

        var enemies = (creature.CombatState?.Enemies ?? Array.Empty<Creature>())
            .Select(e => __instance.GetCreatureNode(e))
            .OfType<NCreature>()
            .ToList();
        if (enemies.Count == 0)
        {
            return;
        }

        // Encounters with a slot scene are positioned by NCombatRoom at their markers.
        if (encounter.HasScene)
        {
            return;
        }

        var widths = enemies
            .Select(n => Math.Max(80f, n.Visuals.Bounds.Size.X * Math.Abs(n.Visuals.Scale.X)))
            .ToList();
        const float gap = 70f;
        var total = widths.Sum() + gap * (enemies.Count - 1);
        var x = Math.Max((960f - total) * 0.5f, 150f);
        for (var i = 0; i < enemies.Count; i++)
        {
            enemies[i].Position = new Vector2(x + widths[i] * 0.5f, 200f - (i % 2) * 40f);
            x += widths[i] + gap;
        }
    }

    private static void AddEyeGlow(NCreature node)
    {
        if (node.Visuals.GetNodeOrNull("CressonEyeGlow") != null)
        {
            return;
        }
        var texture = ResourceLoader.Load<Texture2D>("res://images/vfx/dot.png");
        if (texture == null)
        {
            return;
        }

        var root = new Node2D
        {
            Name = "CressonEyeGlow",
            Position = new Vector2(0f, -165f)
        };
        node.Visuals.AddChild(root);

        var rays = new Sprite2D
        {
            Texture = texture,
            Scale = Vector2.One * 1.5f,
            ZIndex = 2,
            Material = new ShaderMaterial
            {
                Shader = new Shader
                {
                    Code = """
                        shader_type canvas_item;
                        void fragment() {
                            vec2 uv = UV - 0.5;
                            float y = abs(uv.y);
                            float x = abs(uv.x);
                            float lines = pow(abs(cos(uv.y * 58.0)), 34.0);
                            float envelope = smoothstep(0.45, 0.02, y) * smoothstep(0.5, 0.02, x);
                            float alpha = lines * envelope * 0.95;
                            float core = smoothstep(0.12, 0.0, length(uv));
                            vec3 color = mix(vec3(0.55, 0.92, 1.0), vec3(0.01, 0.02, 0.04), core);
                            alpha = max(alpha, core * 0.95);
                            COLOR = vec4(color, alpha);
                        }
                        """
                }
            }
        };
        root.AddChild(rays);

        var pulse = rays.CreateTween().SetLoops();
        pulse.TweenProperty(rays, "modulate:a", 0.75f, 1.4)
            .SetTrans(Tween.TransitionType.Sine);
        pulse.TweenProperty(rays, "modulate:a", 1f, 1.6)
            .SetTrans(Tween.TransitionType.Sine);

        var spread = rays.CreateTween().SetLoops();
        spread.TweenProperty(rays, "scale", new Vector2(1.85f, 1.5f), 1.6)
            .From(new Vector2(1.15f, 1.5f)).SetTrans(Tween.TransitionType.Sine);
        spread.TweenProperty(rays, "scale", new Vector2(1.15f, 1.5f), 1.6)
            .SetTrans(Tween.TransitionType.Sine);
    }
}
