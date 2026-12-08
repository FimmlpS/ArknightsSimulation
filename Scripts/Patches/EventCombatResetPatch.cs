using System.Collections;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Patches;

/// <summary>
/// EventCombatSynchronizer only allows one combat per event. Once our hub's combat has
/// resumed the event, clear the per-player combat slots so the next machine can start.
/// </summary>
[HarmonyPatch(typeof(EventRoom), nameof(EventRoom.Resume))]
internal static class EventCombatResetPatch
{
    [HarmonyPostfix]
    private static void Postfix(EventRoom __instance)
    {
        if (__instance.CanonicalEvent is not SimulationHub)
        {
            return;
        }

        var eventSynchronizer = RunManager.Instance.EventSynchronizer;
        var combatField = AccessTools.Field(typeof(EventSynchronizer), "_combatSynchronizer");
        var combatSynchronizer = combatField?.GetValue(eventSynchronizer);
        if (combatSynchronizer == null)
        {
            return;
        }

        var statesField = AccessTools.Field(typeof(EventCombatSynchronizer), "_states");
        if (statesField?.GetValue(combatSynchronizer) is not IList states)
        {
            return;
        }

        for (var i = 0; i < states.Count; i++)
        {
            states[i] = null;
        }
    }
}
