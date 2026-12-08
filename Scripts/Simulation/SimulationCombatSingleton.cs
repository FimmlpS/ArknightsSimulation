using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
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
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        SimulationBgm.Stop();
        if (room.CombatState.Encounter is ISimulationEncounter && !CombatFailedThisFight)
        {
            SimulationVictoryTransition.Begin();
        }
        return Task.CompletedTask;
    }
}
