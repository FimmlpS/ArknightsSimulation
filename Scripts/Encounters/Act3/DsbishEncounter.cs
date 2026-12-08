using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Monsters.Act3;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Encounters.Act3;

public sealed class DsbishEncounter : CustomEncounterModel, ISimulationEncounter
{
    public DsbishEncounter() : base(RoomType.Boss, autoAdd: false)
    {
    }

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => new MonsterModel[]
    {
        ModelDb.Monster<Dsbish>(),
        ModelDb.Monster<Dsbasi>()
    };

    public override bool IsValidForAct(ActModel act) => act.Index == 2;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return new[]
        {
            (ModelDb.Monster<Dsbish>().ToMutable(), (string?)null),
            (ModelDb.Monster<Dsbasi>().ToMutable(), (string?)null),
            (ModelDb.Monster<Dsbasi>().ToMutable(), (string?)null)
        };
    }
}
