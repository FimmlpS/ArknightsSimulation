using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>Applies the simulation anchor power to every player at the start of a simulation combat.</summary>
public sealed class SimulationCombatSingleton : CustomSingletonModel
{
    public static bool CombatFailedThisFight { get; set; }

    public SimulationCombatSingleton() : base(HookType.Combat)
    {
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        CombatFailedThisFight = false;

        var runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState?.CurrentRoom is not CombatRoom room ||
            room.CombatState.Encounter is not ISimulationEncounter)
        {
            return;
        }

        // Event-initiated combats bypass the normal replay bootstrap in RunManager.
        // Keep replays off for the rest of the run instead of re-enabling before
        // CombatManager writes the replay at combat end.
        RunManager.Instance!.CombatReplayWriter.IsEnabled = false;

        foreach (var player in room.CombatState.Players)
        {
            await PowerCmd.Apply<SimulationAnchorPower>(
                new ThrowingPlayerChoiceContext(), player.Creature, 1m, player.Creature, null);
        }

        foreach (var enemy in room.CombatState.Enemies)
        {
            await ApplyEnemyScaling(enemy);
        }

        var bgm = room.CombatState.Encounter switch
        {
            Encounters.Act2.WillOfSamiEncounter => "wos.ogg",
            Encounters.Act2.WoodCrackEncounter => "ml.ogg",
            Encounters.Act2.CressonEncounter => "plt.ogg",
            Encounters.Act3.EmpgrdEncounter => "empgrd.ogg",
            Encounters.Act3.DsbishEncounter => "dsbish.ogg",
            Encounters.Act3.SmephiEncounter => "smephi1.ogg",
            _ => null
        };
        if (bgm != null)
        {
            MegaCrit.Sts2.Core.Nodes.Audio.NRunMusicController.Instance?.StopMusic();
            SimulationBgm.Play(bgm);
        }

        // Save at the start of the fight, like a normal room-entry save. The hub is stored as
        // the pre-finished room and PendingBattle tells it to re-enter this exact encounter,
        // so SL cannot return to the hub and reroll the battle.
        var mod = SimulationState.Get(runState);
        if (mod != null)
        {
            mod.PendingBattle = room.CombatState.Encounter.Id.ToString();
        }
        if (runState.BaseRoom != null)
        {
            await SaveManager.Instance.SaveRun(runState.BaseRoom);
        }
    }

    /// <summary>
    /// Enemies summoned mid-combat (including enemies from other mods) also receive the simulation
    /// scaling. Initial enemies are handled in BeforeCombatStart.
    /// </summary>
    public override async Task AfterCreatureAddedToCombat(Creature creature)
    {
        if (creature.Side != CombatSide.Enemy || creature.CombatState == null
            || creature.CombatState.Encounter is not ISimulationEncounter)
        {
            return;
        }

        await ApplyEnemyScaling(creature);
        creature.PrepareForNextTurn(creature.CombatState.PlayerCreatures, rollNewMove: false);
    }

    private static async Task ApplyEnemyScaling(Creature enemy)
    {
        if (enemy.IsDead || enemy.GetPower<SimulationEnemyScalingPower>() != null)
        {
            return;
        }

        var roomType = enemy.CombatState?.Encounter?.RoomType ?? RoomType.Monster;
        var attackMultiplier = SimulationScaling.Multiplier(roomType) * SimulationAscension.Factor;
        var hpMultiplier = SimulationAscension.Factor;
        if (attackMultiplier == 1m && hpMultiplier == 1m)
        {
            return;
        }

        await PowerCmd.Apply<SimulationEnemyScalingPower>(
            new ThrowingPlayerChoiceContext(), enemy, 1m, null, null);
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        SimulationBgm.Stop();
        // The victory transition and the room switch are driven together from
        // ProceedWithoutRewards so the combat scene stays visible for the death wait.
        return Task.CompletedTask;
    }
}
