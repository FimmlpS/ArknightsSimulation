using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Monsters.Act2;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Encounters.Act2;

public sealed class WillOfSamiEncounter : CustomEncounterModel, ISimulationEncounter
{
    public WillOfSamiEncounter() : base(RoomType.Boss, autoAdd: false)
    {
    }

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        new[] { ModelDb.Monster<WillOfSamiMonster>() };

    public override bool IsValidForAct(ActModel act) => act.Index == 1;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return new[]
        {
            (ModelDb.Monster<WillOfSamiMonster>().ToMutable(), (string?)null)
        };
    }
}
