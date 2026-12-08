using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Monsters.Act2;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Encounters.Act2;

public sealed class CressonEncounter : CustomEncounterModel, ISimulationEncounter
{
    public CressonEncounter() : base(RoomType.Boss, autoAdd: false)
    {
    }

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => new MonsterModel[]
    {
        ModelDb.Monster<Cresson>(),
        ModelDb.Monster<CressonNursery>()
    };

    public override bool IsValidForAct(ActModel act) => act.Index == 1;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return new[]
        {
            (ModelDb.Monster<Cresson>().ToMutable(), (string?)null),
            (ModelDb.Monster<CressonNursery>().ToMutable(), (string?)null)
        };
    }
}
