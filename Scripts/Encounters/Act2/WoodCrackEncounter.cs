using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Monsters.Act2;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Encounters.Act2;

public sealed class WoodCrackEncounter : CustomEncounterModel, ISimulationEncounter
{
    public WoodCrackEncounter() : base(RoomType.Boss, autoAdd: false)
    {
    }

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => new MonsterModel[]
    {
        ModelDb.Monster<WoodCrack>(),
        ModelDb.Monster<SamiWarSoldier>()
    };

    public override bool IsValidForAct(ActModel act) => act.Index == 1;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return new[]
        {
            (ModelDb.Monster<WoodCrack>().ToMutable(), (string?)null),
            (ModelDb.Monster<SamiWarSoldier>().ToMutable(), (string?)null),
            (ModelDb.Monster<SamiWarSoldier>().ToMutable(), (string?)null)
        };
    }
}
