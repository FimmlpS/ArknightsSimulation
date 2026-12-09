using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Patches;

[HarmonyPatch(typeof(RunManager), nameof(RunManager.CleanUp))]
internal static class SimulationBgmCleanupPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        SimulationBgm.Stop();
    }
}

[HarmonyPatch(typeof(NMainMenu), "_Ready")]
internal static class SimulationBgmMainMenuPatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        SimulationBgm.Stop();
    }
}
