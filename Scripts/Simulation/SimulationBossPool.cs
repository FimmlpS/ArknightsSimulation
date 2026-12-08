using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using ArknightsSimulation.Scripts.Encounters.Act2;
using ArknightsSimulation.Scripts.Encounters.Act3;

namespace ArknightsSimulation.Scripts.Simulation;

public static class SimulationBossPool
{
    public static IReadOnlyList<EncounterModel> ForAct(IRunState runState)
    {
        return runState.CurrentActIndex switch
        {
            1 => new EncounterModel[]
            {
                ModelDb.Encounter<WillOfSamiEncounter>(),
                ModelDb.Encounter<WoodCrackEncounter>(),
                ModelDb.Encounter<CressonEncounter>()
            },
            2 => new EncounterModel[]
            {
                ModelDb.Encounter<EmpgrdEncounter>(),
                ModelDb.Encounter<DsbishEncounter>(),
                ModelDb.Encounter<SmephiEncounter>()
            },
            _ => Array.Empty<EncounterModel>()
        };
    }

    public static int Remaining(IRunState? runState, SimulationModifier mod)
    {
        if (runState == null)
        {
            return 0;
        }
        var pool = Parse(mod.BossPool);
        return pool.Count > 0 ? pool.Count : ForAct(runState).Count;
    }

    public static EncounterModel? Next(IRunState runState, SimulationModifier mod)
    {
        var actPool = ForAct(runState);
        if (actPool.Count == 0)
        {
            return null;
        }

        var pool = Parse(mod.BossPool);
        if (pool.Count == 0)
        {
            pool = actPool.Select(e => e.Id.Entry).ToList();
            Shuffle(pool, runState.Rng.UpFront);
        }

        var entry = pool[0];
        pool.RemoveAt(0);
        mod.BossPool = string.Join(',', pool);
        return actPool.FirstOrDefault(e => e.Id.Entry == entry);
    }

    private static List<string> Parse(string state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return new List<string>();
        }
        return state.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
    }

    private static void Shuffle(List<string> list, Rng rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
