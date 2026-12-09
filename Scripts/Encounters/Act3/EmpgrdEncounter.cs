using System.Collections.Generic;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Monsters.Act3;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Encounters.Act3;

public sealed class EmpgrdEncounter : CustomEncounterModel, ISimulationEncounter
{
    public EmpgrdEncounter() : base(RoomType.Boss, autoAdd: false)
    {
    }

    protected override string ScenePath =>
        "res://ArknightsSimulation/scenes/encounters/boss_solo_slot.tscn";

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters =>
        new[] { ModelDb.Monster<Empgrd>() };

    public override bool IsValidForAct(ActModel act) => act.Index == 2;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        return new (MonsterModel, string?)[]
        {
            (ModelDb.Monster<Empgrd>().ToMutable(), "leaderSlot")
        };
    }
}
