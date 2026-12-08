using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;

namespace ArknightsSimulation.Scripts.Patches;

/// <summary>
/// Allows the game's built-in --scenario / --autoslay test runners when launched with --sim-test.
/// Never enabled in a normal run.
/// </summary>
[HarmonyPatch(typeof(NGame), nameof(NGame.IsReleaseGame))]
internal static class TestModePatch
{
    private static readonly bool Enabled =
        CommandLineHelper.HasArg("sim-test") || CommandLineHelper.HasArg("simtest");

    [HarmonyPrefix]
    private static bool Prefix(ref bool __result)
    {
        if (!Enabled)
        {
            return true;
        }
        __result = false;
        return false;
    }
}
