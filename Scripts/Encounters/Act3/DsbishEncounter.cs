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

    protected override string ScenePath =>
        "res://ArknightsSimulation/scenes/encounters/boss_three_slots.tscn";

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => new MonsterModel[]
    {
        ModelDb.Monster<Dsbish>(),
        ModelDb.Monster<Dsbasi>()
    };

    public override bool IsValidForAct(ActModel act) => act.Index == 2;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return new (MonsterModel, string?)[]
        {
            (ModelDb.Monster<Dsbasi>().ToMutable(), "slot1"),
            (ModelDb.Monster<Dsbasi>().ToMutable(), "slot2"),
            (ModelDb.Monster<Dsbish>().ToMutable(), "leaderSlot")
        };
    }
}
