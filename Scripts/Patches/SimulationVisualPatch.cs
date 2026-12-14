using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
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
                CressonNursery => 0.3f,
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

        // Use ST2's own front/behind VFX layers (the same containers Shiv uses):
        // combat VFX above SceneContainer (-10), back VFX behind units, both below UI (0).
        if (node.Visuals.GetNodeOrNull("StrongholdVfx") is Node vfxNode && NCombatRoom.Instance != null)
        {
            vfxNode.Call("set_vfx_containers",
                NCombatRoom.Instance.CombatVfxContainer,
                NCombatRoom.Instance.BackCombatVfxContainer);
        }

        if (creature.Monster is WoodCrack)
        {
            EnsureWoodCrackBoneAnchor(node);
            Act2BossVfx.SetHpRatio(creature);
        }

        if (encounter is CressonEncounter)
        {
            if (creature.Monster is Cresson cresson)
            {
                // Slot-marked initial spawn is already placed by NCombatRoom at
                // the 3x3 marker; later moves/reloads follow the synced GridCell.
                if (cresson.GridCell >= 0 && cresson.GridCell < CressonFormation.Cells.Length
                    && creature.SlotName != CressonFormation.SlotName(cresson.GridCell))
                {
                    CressonFormation.Position(creature, cresson.GridCell);
                }
                EnsureCressonBoneAnchor(node);
                node.Visuals.GetNodeOrNull("StrongholdVfx")?.Call("set_aura_visible", true);
                Callable.From(() => Act2BossVfx.RefreshCressonInvincibility(creature.CombatState))
                    .CallDeferred();
            }
            else if (creature.Monster is CressonNursery nursery)
            {
                // Summoned nurseries have no slot: place them on their synced
                // GridCell during AddCreature (before the first rendered frame).
                if (nursery.GridCell >= 0 && nursery.GridCell < CressonFormation.Cells.Length
                    && creature.SlotName != CressonFormation.SlotName(nursery.GridCell))
                {
                    CressonFormation.Position(creature, nursery.GridCell);
                }
                // The nursery shares Cresson's scene; it must not inherit her effects.
                Act2BossVfx.Disable(creature);
                CressonFormation.BringBossToFront(creature.CombatState);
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

    private static void EnsureWoodCrackBoneAnchor(NCreature node)
    {
        if (node.Visuals.FindChild("BehindBodyAnchor", true, false) != null
            || node.Visuals.GetNodeOrNull("BodyAnchor") != null)
        {
            return;
        }
        var spine = node.Visuals.SpineBody;
        var skeleton = spine?.GetSkeleton();
        var bone = "";
        foreach (var candidate in new[] { "F_Body", "F_Face", "Bone", "Body" })
        {
            if (skeleton?.FindBone(candidate) != null)
            {
                bone = candidate;
                break;
            }
        }
        if (bone == "")
        {
            bone = "F_Body";
        }
        var boneTransform = spine?.GetGlobalBoneTransform(bone);
        var behind = node.Visuals.GetNodeOrNull("BehindVfxHost") as Node2D;
        var host = behind ?? node.Visuals.GetNodeOrNull("StrongholdVfx") as Node2D;
        if (host == null)
        {
            return;
        }
        var anchor = new NSpineSpriteBoneFollower
        {
            Name = behind != null ? "BehindBodyAnchor" : "BodyAnchor"
        };
        host.AddChild(anchor);
        if (spine != null)
        {
            anchor.SetSpineSprite(spine, bone);
        }
        if (boneTransform.HasValue)
        {
            anchor.GlobalPosition = boneTransform.Value.Origin;
        }
    }

    /// <summary>
    /// The original effect's white ring (guangyun_01) and the persistent
    /// buff are placed by the shared pipeline; this method only provides the
    /// Spine Body bone anchor so both follow the idle animation.
    /// </summary>
    private static void EnsureCressonBoneAnchor(NCreature node)
    {
        if (node.Visuals.GetNodeOrNull("BodyAnchor") != null)
        {
            return;
        }
        var spine = node.Visuals.SpineBody;
        var skeleton = spine?.GetSkeleton();
        var bone = skeleton?.FindBone("Body") != null ? "Body" : "Head";
        var boneTransform = spine?.GetGlobalBoneTransform(bone);
        if (node.Visuals.GetNodeOrNull("StrongholdVfx") is not Node2D vfx)
        {
            return;
        }
        var anchor = new NSpineSpriteBoneFollower { Name = "BodyAnchor" };
        vfx.AddChild(anchor);
        if (spine != null)
        {
            anchor.SetSpineSprite(spine, bone);
        }
        if (boneTransform.HasValue)
        {
            anchor.GlobalPosition = boneTransform.Value.Origin;
        }
    }
}

[HarmonyPatch(typeof(NCreature), nameof(NCreature.SetAnimationTrigger))]
internal static class CressonNurseryDeathPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NCreature __instance, string trigger)
    {
        if (trigger == "Dead" && __instance.Entity?.Monster is CressonNursery)
        {
            // No death animation for the nursery: hide it immediately and
            // suppress the shared Cresson "Die" spine clip.
            __instance.Visuals.Visible = false;
            return false;
        }
        return true;
    }
}
