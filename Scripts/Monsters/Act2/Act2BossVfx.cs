using System;
using System.Linq;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

/// <summary>
/// Calls the pre-made <c>StrongholdVfx</c> node in each Act 2 boss scene.
/// The node owns the generated official effect scenes; this helper only
/// locates it on the creature and forwards the battle event.
/// </summary>
internal static class Act2BossVfx
{
    private const string NodeName = "StrongholdVfx";

    public static void PlayAttackStart(Creature creature) => Call(creature, "play_attack_start");

    public static void PlayAttackHit(Creature creature) => Call(creature, "play_attack_hit");

    public static void PlayAttackHitAt(Creature creature, Creature? target)
        => CallAt(creature, "play_attack_hit_at", target, "play_attack_hit");

    public static void PlaySkillStart(Creature creature) => Call(creature, "play_skill_start");

    public static void PlaySkillHitAt(Creature creature, Creature? target)
        => CallAt(creature, "play_skill_hit_at", target, null);

    public static void PlayPhaseTwo(Creature creature) => Call(creature, "play_phase_two");

    public static void PlayDiffusion(Creature creature) => Call(creature, "play_diffusion");

    /// <summary>Full-screen fog goes into the combat VFX container, under units and their bars.</summary>
    public static void PlayFullscreen(Creature creature)
    {
        var vfx = Find(creature);
        var container = NCombatRoom.Instance?.CombatVfxContainer;
        if (vfx != null && container != null && vfx.HasMethod("play_fullscreen"))
        {
            vfx.Call("play_fullscreen", container);
        }
    }

    public static void SetHpRatio(Creature creature)
    {
        var vfx = Find(creature);
        if (vfx == null || !vfx.HasMethod("set_hp_ratio"))
        {
            return;
        }
        var max = Math.Max(1, creature.MaxHp);
        vfx.Call("set_hp_ratio", (float)creature.CurrentHp / max);
    }

    public static void SetInvincible(Creature creature, bool on)
    {
        var vfx = Find(creature);
        if (vfx != null && vfx.HasMethod("set_invincible"))
        {
            vfx.Call("set_invincible", on);
        }
    }

    /// <summary>
    /// Cresson's aura is hidden only for a local player who currently holds
    /// MatrixPower (the power that ignores NonAndExistence); other players in
    /// the same fight still see it.
    /// </summary>
    public static void RefreshCressonInvincibility(ICombatState? state)
    {
        if (state == null)
        {
            return;
        }
        var cresson = state.Enemies.FirstOrDefault(e => e.Monster is Cresson);
        if (cresson == null)
        {
            return;
        }
        var hidden = false;
        try
        {
            hidden = LocalContext.GetMe(state)?.Creature.GetPower<MatrixPower>() != null;
        }
        catch (InvalidOperationException)
        {
            // Not the host/not in this combat; keep the aura visible.
        }
        SetCressonAura(cresson, !hidden);
    }

    public static void SetCressonAura(Creature creature, bool on)
    {
        var vfx = Find(creature);
        if (vfx != null && vfx.HasMethod("set_aura_visible"))
        {
            vfx.Call("set_aura_visible", on);
        }
    }

    public static void Disable(Creature creature)
    {
        var vfx = Find(creature);
        if (vfx != null && vfx.HasMethod("disable_vfx"))
        {
            vfx.Call("disable_vfx");
        }
    }

    public static void PlayMoveBegin(Creature creature) => Call(creature, "play_move_begin");

    public static void PlayMoveEnd(Creature creature) => Call(creature, "play_move_end");

    public static void PlayDeath(Creature creature)
    {
        var node = NCombatRoom.Instance?.GetCreatureNodeIncludingDying(creature);
        var vfx = node?.Visuals.GetNodeOrNull<Node>(NodeName);
        if (vfx != null && vfx.HasMethod("play_death"))
        {
            vfx.Call("play_death");
        }
    }

    private static void Call(Creature creature, string method)
    {
        var vfx = Find(creature);
        if (vfx != null && vfx.HasMethod(method))
        {
            vfx.Call(method);
        }
    }

    private static void CallAt(Creature creature, string method, Creature? target, string? fallback)
    {
        var vfx = Find(creature);
        if (vfx == null)
        {
            return;
        }

        var targetNode = target == null ? null : NCombatRoom.Instance?.GetCreatureNode(target);
        if (targetNode != null && vfx.HasMethod(method))
        {
            // Use the game's own VFX spawn marker (%CenterPos) rather than a
            // guessed pixel offset above the target's feet.
            var spawn = targetNode.Visuals.VfxSpawnPosition;
            vfx.Call(method, spawn != null ? spawn.GlobalPosition : targetNode.GlobalPosition);
            return;
        }

        if (!string.IsNullOrEmpty(fallback) && vfx.HasMethod(fallback))
        {
            vfx.Call(fallback);
        }
    }

    private static Node? Find(Creature creature)
    {
        var node = NCombatRoom.Instance?.GetCreatureNode(creature);
        return node?.Visuals.GetNodeOrNull<Node>(NodeName);
    }
}
