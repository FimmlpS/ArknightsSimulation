using System;
using System.Linq;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>
/// Runtime enhancement: starts at 100%, +15% per victory of the same room type in this act.
/// The 125% design baseline is baked into the base values, not applied here.
/// </summary>
public static class SimulationScaling
{
    public const decimal PerWin = 0.15m;

    public static int Wins(RoomType type)
    {
        var runState = RunManager.Instance?.DebugOnlyGetState();
        var mod = SimulationState.Get(runState);
        if (mod == null)
        {
            return 0;
        }
        return type switch
        {
            RoomType.Boss => mod.BossWins,
            RoomType.Elite => mod.EliteWins,
            RoomType.Monster => mod.NormalWins,
            _ => 0
        };
    }

    public static decimal Multiplier(RoomType type) => 1m + PerWin * Wins(type);

    public static int Scale(int baseValue, RoomType type)
    {
        return Math.Max(0, (int)Math.Round(baseValue * Multiplier(type) * SimulationAscension.Factor));
    }

    public static decimal Scale(decimal baseValue, RoomType type)
    {
        return Math.Max(0m, Math.Round(baseValue * Multiplier(type) * SimulationAscension.Factor, 2));
    }

    public static int RemainingBosses(IRunState? runState)
    {
        var mod = SimulationState.Get(runState);
        if (mod == null || runState == null)
        {
            return 0;
        }
        return SimulationBossPool.Remaining(runState, mod);
    }
}
