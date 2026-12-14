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

    protected override string ScenePath =>
        "res://ArknightsSimulation/scenes/encounters/cresson_formation_slots.tscn";

    public override bool ShouldGiveRewards => false;

    public override IEnumerable<MonsterModel> AllPossibleMonsters => new MonsterModel[]
    {
        ModelDb.Monster<Cresson>(),
        ModelDb.Monster<CressonNursery>()
    };

    public override bool IsValidForAct(ActModel act) => act.Index == 1;

    protected override IReadOnlyList<(MonsterModel, string?)> GenerateMonsters()
    {
        var boss = (Cresson)ModelDb.Monster<Cresson>().ToMutable();
        boss.GridCell = CressonFormation.CenterCell;
        var nursery = (CressonNursery)ModelDb.Monster<CressonNursery>().ToMutable();
        nursery.GridCell = CressonFormation.NurseryStartCell;
        // Official slot markers place both creatures directly on their 3x3
        // anchors on every client when the room is built (no post-spawn snap).
        return new[]
        {
            ((MonsterModel)boss, (string?)CressonFormation.SlotName(boss.GridCell)),
            ((MonsterModel)nursery, (string?)CressonFormation.SlotName(nursery.GridCell))
        };
    }
}
