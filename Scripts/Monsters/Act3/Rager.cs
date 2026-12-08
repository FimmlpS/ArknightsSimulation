using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Rager : SimulationBossMonster
{
    protected override int BaseHp => 360;
    protected override int AscensionHp => 380;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/rager_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("RAGER_ATTACK", AttackMove, new SingleAttackIntent(Scaled(18)));
        attack.FollowUpState = attack;
        return new MonsterMoveStateMachine(new MonsterState[] { attack }, attack);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await PowerCmd.Apply<MinionPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(18)).FromMonster(this).Execute(null);
    }
}
