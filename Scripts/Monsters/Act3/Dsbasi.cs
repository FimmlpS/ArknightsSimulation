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

public sealed class Dsbasi : SimulationBossMonster
{
    protected override int BaseHp => 150;
    protected override int AscensionHp => 165;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/dsbasi_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("DSBASI_ATTACK", AttackMove, new SingleAttackIntent(Scaled(9)));
        attack.FollowUpState = attack;
        return new MonsterMoveStateMachine(new MonsterState[] { attack }, attack);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<MinionPower>(ctx, Creature, 1m, Creature, null);
        await PowerCmd.Apply<ThornsPower>(ctx, Creature, 2m, Creature, null);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(9)).FromMonster(this).Execute(null);
    }
}
