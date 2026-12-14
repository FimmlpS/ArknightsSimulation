using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using Godot;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using ArknightsSimulation.Scripts.Encounters.Act2;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>
/// The intermission hub. It intentionally uses a custom layout; the UI is built by SimulationHubNode.
/// </summary>
public sealed class SimulationHub : CustomEventModel
{
    public SimulationHub() : base(autoAdd: false)
    {
    }

    public override bool IsShared => true;

    public override EventLayoutType LayoutType => EventLayoutType.Custom;

    public override IEnumerable<string> GetAssetPaths(IRunState runState) => new[]
    {
        "res://ArknightsSimulation/scenes/events/simulation_hub.tscn",
        "res://ArknightsSimulation/scenes/closure_merchant.tscn",
        "res://ArknightsSimulation/scenes/sim_machine_normal_enemy.tscn",
        "res://ArknightsSimulation/scenes/sim_machine_elite_enemy.tscn",
        "res://ArknightsSimulation/scenes/sim_machine_boss_enemy.tscn"
    };

    protected override IReadOnlyList<EventOption> GenerateInitialOptions()
    {
        // Hidden options used by the custom UI for multiplayer voting. Index order is stable:
        // 0 normal, 1 elite, 2 boss, 3 leave.
        return new[]
        {
            Option(NormalBattle),
            Option(EliteBattle),
            Option(BossBattle),
            Option(LeaveHub)
        };
    }

    private Task NormalBattle() => Task.CompletedTask;

    private Task EliteBattle() => Task.CompletedTask;

    private Task BossBattle()
    {
        StartBossBattle();
        return Task.CompletedTask;
    }

    public void VoteBossBattle()
    {
        RunManager.Instance.EventSynchronizer.ChooseLocalOption(2);
    }

    public void VoteLeave()
    {
        RunManager.Instance.EventSynchronizer.ChooseLocalOption(3);
    }

    public override async Task AfterEventStarted()
    {
        await base.AfterEventStarted();
        if (Owner != null)
        {
            SimulationState.Ensure(Owner.RunState);
            await SimulationState.EnterHub(Owner.RunState);
            var mod = Modifier;
            if (mod != null)
            {
                foreach (var player in Owner.RunState.Players)
                {
                    SimulationShop.EnsureOffers(mod, player);
                }
            }
            SimulationBgm.Play("hub.mp3");

            if (mod != null && !string.IsNullOrEmpty(mod.PendingBattle))
            {
                EncounterModel? encounter = null;
                try
                {
                    encounter = ModelDb.GetById<EncounterModel>(
                        ModelId.Deserialize(mod.PendingBattle));
                }
                catch
                {
                    mod.PendingBattle = "";
                }

                if (encounter != null)
                {
                    EnterCombatWithoutExitingEvent(
                        encounter, Array.Empty<Reward>(), shouldResumeAfterCombat: true);
                }
            }
        }
    }

    public override async Task Resume(MegaCrit.Sts2.Core.Rooms.AbstractRoom room)
    {
        await base.Resume(room);
        // Each EventOption can only be chosen once; rebuild the hidden vote options
        // after every combat so the next machine can be used.
        SetEventState(PageDescription("INITIAL"), GenerateInitialOptions());
        SimulationBgm.Play("hub.mp3");

        var mod = Modifier;
        if (mod != null && !string.IsNullOrEmpty(mod.PendingBattle))
        {
            mod.PendingBattle = "";
            if (Owner?.RunState.CurrentRoom != null)
            {
                await SaveManager.Instance.SaveRun(Owner.RunState.CurrentRoom);
            }
        }
    }

    /// <summary>Leave the hub and continue the run.</summary>
    public async Task LeaveHub()
    {
        if (Owner == null)
        {
            return;
        }
        if (Modifier is { } mod)
        {
            mod.PendingBattle = "";
        }
        await SimulationState.ExitHub(Owner.RunState);
        SimulationBgm.Stop();
        SimulationTransition.Active = true;
        // Called from an event option task; entering the next act exits this event,
        // so defer it until the option task has completed.
        _ = MegaCrit.Sts2.Core.Helpers.TaskHelper.RunSafely(LeaveAfterOptionAsync());
    }

    private async Task LeaveAfterOptionAsync()
    {
        await NGame.Instance!.ToSignal(NGame.Instance.GetTree(), SceneTree.SignalName.ProcessFrame);
        ClearStaleActBanners();
        await RunManager.Instance.EnterNextAct();
    }

    private static void ClearStaleActBanners()
    {
        var mapScreen = MegaCrit.Sts2.Core.Nodes.NRun.Instance?.GlobalUi.MapScreen;
        if (mapScreen == null)
        {
            return;
        }
        foreach (var child in mapScreen.GetChildren())
        {
            if (child is NActBanner banner)
            {
                banner.QueueFree();
            }
        }
    }

    public SimulationModifier? Modifier => Owner == null ? null : SimulationState.Get(Owner.RunState);

    public int Tokens => Owner == null ? 0 : SimulationState.GetTokens(Owner.RunState, Owner);

    public int RemainingBosses => Owner == null ? 0 : SimulationScaling.RemainingBosses(Owner.RunState);

    /// <summary>Start the next boss in this act's pool.</summary>
    private void StartBossBattle()
    {
        if (Owner == null)
        {
            return;
        }
        var runState = Owner.RunState;
        var mod = Modifier;
        if (mod == null || mod.IsFailed(RoomType.Boss, runState.CurrentActIndex) || RemainingBosses <= 0)
        {
            return;
        }

        var encounter = SimulationBossPool.Next(runState, mod);
        if (encounter == null)
        {
            return;
        }

        mod.PendingBattle = encounter.Id.ToString();
        SimulationTransition.Active = true;
        EnterCombatWithoutExitingEvent(encounter, Array.Empty<Reward>(), shouldResumeAfterCombat: true);
    }
}
