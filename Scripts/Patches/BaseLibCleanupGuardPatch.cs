using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace ArknightsSimulation.Scripts.Patches;

[HarmonyPatch(typeof(CustomMessageWrapper), "Unregister")]
internal static class CustomMessageUnregisterGuard
{
    [HarmonyPrefix]
    private static bool Prefix(INetGameService? messageBuffer) => messageBuffer != null;
}

[HarmonyPatch(typeof(CustomTargetedMessageWrapper), "Unregister")]
internal static class CustomTargetedMessageUnregisterGuard
{
    [HarmonyPrefix]
    private static bool Prefix(RunLocationTargetedMessageBuffer? messageBuffer) => messageBuffer != null;
}
