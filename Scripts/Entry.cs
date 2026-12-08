using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace ArknightsSimulation.Scripts;

[ModInitializer("Init")]
public class Entry
{
    private static Harmony? _harmony;

    public static void Init()
    {
        _harmony = new Harmony("sts2.fimmlps.arknightssimulation");
        _harmony.PatchAll();
        ScriptManagerBridge.LookupScriptsInAssembly(typeof(Entry).Assembly);
        ArknightsSimulation.Scripts.Simulation.SimulationTransition.Preload();
        Log.Debug("ArknightsSimulation initialized!");
    }
}
