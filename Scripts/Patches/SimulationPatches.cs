using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Patches;

/// <summary>Redirects the hub's custom event layout to the mod folder.</summary>
[HarmonyPatch(typeof(EventModel), nameof(EventModel.CreateScene))]
internal static class HubScenePatch
{
    private const string HubScenePath = "res://ArknightsSimulation/scenes/events/simulation_hub.tscn";

    [HarmonyPrefix]
    private static bool Prefix(EventModel __instance, ref PackedScene __result)
    {
        if (__instance is not SimulationHub)
        {
            return true;
        }
        __result = PreloadManager.Cache.GetScene(HubScenePath);
        return false;
    }
}

/// <summary>
/// Simulation encounters give no rewards, so vanilla goes straight to
/// ProceedWithoutRewards after ~1s and resumes the hub. Hold that call for the
/// per-boss death animation, start the victory cover, and only then switch rooms.
/// </summary>
[HarmonyPatch(typeof(NCombatUi), nameof(NCombatUi.ProceedWithoutRewards))]
internal static class SimulationProceedWithoutRewardsDelayPatch
{
    [HarmonyPrefix]
    private static bool Prefix(ref Task __result)
    {
        var runState = RunManager.Instance?.DebugOnlyGetState();
        if (runState?.CurrentRoom is not CombatRoom room ||
            room.CombatState.Encounter is not ISimulationEncounter ||
            SimulationCombatSingleton.CombatFailedThisFight)
        {
            return true;
        }

        var encounter = room.CombatState.Encounter;
        __result = ProceedAfterDeathAsync(encounter);
        return false;
    }

    private static async Task ProceedAfterDeathAsync(EncounterModel encounter)
    {
        await SimulationVictoryTransition.WaitDeathAndCover(encounter);
        await RunManager.Instance!.ProceedFromTerminalRewardsScreenAsync();
    }
}

/// <summary>
/// On the final boss rewards screen, the normal Proceed button now enters the simulation hub
/// directly instead of starting the act change. A one-time save happens after the hub loads.
/// </summary>
[HarmonyPatch(typeof(NRewardsScreen), "OnProceedButtonPressed")]
internal static class RewardsProceedIntoHubPatch
{
    private static bool _entering;

    [HarmonyPrefix]
    private static bool Prefix(NRewardsScreen __instance, NButton _)
    {
        var runState = AccessTools.FieldRefAccess<NRewardsScreen, IRunState>("_runState")(__instance);
        var isTerminal = AccessTools.FieldRefAccess<NRewardsScreen, bool>("_isTerminal")(__instance);
        if (!isTerminal || runState?.CurrentRoom?.RoomType != RoomType.Boss)
        {
            return true;
        }

        // Multiplayer entry voting/synchronization is not implemented yet.
        if (runState == null || runState.Players.Count > 1)
        {
            return true;
        }
        // Create the simulation state only when entering the hub. Keeping it out
        // of RunState.Modifiers during normal Act 1 keeps Neow's Ancient room
        // behaving like vanilla (Neow switches to modifier-only options when any
        // modifier is present, leaving an empty event for our internal state).
        if (SimulationState.Ensure(runState) == null)
        {
            return true;
        }

        if (!IsFinalBossRoom(runState))
        {
            return true;
        }

        if (_entering)
        {
            return false;
        }

        _entering = true;
        TaskHelper.RunSafely(EnterHubAndSaveAsync());
        return false;
    }

    private static async Task EnterHubAndSaveAsync()
    {
        try
        {
            SimulationTransition.Active = true;
            var rm = RunManager.Instance;
            NOverlayStack.Instance?.Clear();
            NMapScreen.Instance?.Close(animateOut: false);
            await rm.FadeOut();
            await rm.EnterRoom(new EventRoom(ModelDb.Event<SimulationHub>()));
            await rm.FadeIn();

            var runState = rm.DebugOnlyGetState();
            if (runState == null)
            {
                await SaveManager.Instance.SaveRun(null);
                return;
            }

            // The hub counts as its own floor. The map point is still the boss point, so the
            // load path uses the map row + 1; keep the live value in sync.
            var hubFloor = runState.CurrentMapCoord is { } coord
                ? coord.row + 1
                : runState.ActFloor + 1;
            if (hubFloor > runState.ActFloor)
            {
                runState.ActFloor = hubFloor;
            }

            // Save the hub itself as the pre-finished room. Otherwise loading walks back to the
            // final boss map point and restarts that combat.
            await SaveManager.Instance.SaveRun(runState.CurrentRoom);
        }
        finally
        {
            _entering = false;
        }
    }

    private static bool IsFinalBossRoom(IRunState runState)
    {
        var map = runState.Map;
        if (map == null)
        {
            return true;
        }

        if (runState.CurrentMapPoint is { } currentPoint &&
            currentPoint.Children.Any(child => child.PointType == MapPointType.Boss))
        {
            return false;
        }

        var act = runState.Act;
        if (act.SecondBossEncounter != null)
        {
            if (runState.CurrentRoom is CombatRoom room && room.Encounter.Id == act.BossEncounter.Id)
            {
                return false;
            }
            if (map.SecondBossMapPoint != null && runState.CurrentMapPoint == map.BossMapPoint)
            {
                return false;
            }
        }

        var finalPoint = map.SecondBossMapPoint ?? map.BossMapPoint;
        if (finalPoint != null && runState.CurrentMapPoint != null &&
            (runState.CurrentMapPoint == map.BossMapPoint ||
             runState.CurrentMapPoint == map.SecondBossMapPoint))
        {
            return runState.CurrentMapPoint == finalPoint;
        }
        return true;
    }
}
