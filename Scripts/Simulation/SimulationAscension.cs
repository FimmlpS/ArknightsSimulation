using MegaCrit.Sts2.Core.Runs;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>
/// The simulation bosses are designed at max ascension; lower ascensions reduce HP/damage.
/// A0 85%, A1-3 90%, A4-7 95%, A8+ 100%.
/// </summary>
public static class SimulationAscension
{
    public static int Level =>
        RunManager.Instance?.DebugOnlyGetState()?.AscensionLevel ?? 0;

    public static decimal Factor => Level switch
    {
        >= 8 => 1m,
        >= 4 => 0.95m,
        >= 1 => 0.90m,
        _ => 0.85m
    };
}
