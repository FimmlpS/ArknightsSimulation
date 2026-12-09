using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// In the simulation, the last living player cannot truly die. A lethal hit on the last
/// player heals the whole party to full, marks the act's simulation as failed, and ends combat.
/// </summary>
public sealed class SimulationAnchorPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";

    public override bool ShouldDie(Creature creature)
    {
        if (creature != Owner || Owner.CombatState == null)
        {
            return true;
        }

        // Let a player die normally if a teammate is still alive (vanilla multiplayer revive).
        return Owner.CombatState.Players.Any(p => p.Creature != creature && !p.Creature.IsDead);
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        var combatState = Owner.CombatState;
        if (combatState == null)
        {
            return;
        }

        var mod = SimulationState.Get(combatState.RunState);
        if (mod != null)
        {
            var roomType = (combatState.RunState.CurrentRoom as CombatRoom)?.Encounter?.RoomType
                ?? RoomType.Boss;
            mod.MarkFailed(roomType, combatState.RunState.CurrentActIndex);
        }
        SimulationCombatSingleton.CombatFailedThisFight = true;
        SimulationFailureTransition.Begin();

        foreach (var player in combatState.Players)
        {
            await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.MaxHp);
        }

        CombatManager.Instance.LoseCombat();
        _ = TaskHelper.RunSafely(ReturnToHubAsync(combatState));
    }

    private static async Task ReturnToHubAsync(ICombatState combatState)
    {
        var game = NGame.Instance;
        var tree = game?.GetTree();
        for (var i = 0; i < 600 && CombatManager.Instance.IsInProgress; i++)
        {
            if (game == null || tree == null)
            {
                break;
            }
            await game.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        }

        foreach (var player in combatState.Players)
        {
            await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.MaxHp);
        }

        if (RunManager.Instance.DebugOnlyGetState()?.CurrentRoom is CombatRoom)
        {
            await RunManager.Instance.ProceedFromTerminalRewardsScreenAsync();
        }

        if (game != null && tree != null)
        {
            await game.ToSignal(tree.CreateTimer(0.6), SceneTreeTimer.SignalName.Timeout);
        }
        await SimulationFailureTransition.Reveal(1.5f);
    }
}
