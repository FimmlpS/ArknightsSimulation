using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class SamiWarSoldier : SimulationBossMonster
{
    protected override int BaseHp => 45;
    protected override int AscensionHp => 50;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/sami_war_soldier_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var buff = new MoveState("SOLDIER_BUFF", BuffMove, new BuffIntent(), new DefendIntent());
        var attack = new MoveState("SOLDIER_ATTACK", AttackMove, new MultiAttackIntent(Scaled(4), 2));

        buff.FollowUpState = attack;
        attack.FollowUpState = buff;

        return new MonsterMoveStateMachine(new MonsterState[] { buff, attack }, buff);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await PowerCmd.Apply<MinionPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }

    private async Task BuffMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, Creature, Scaled(2), Creature, null);
        await PowerCmd.Apply<PlatingPower>(ctx, Creature, Scaled(2), Creature, null);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(4))
            .FromMonster(this)
            .WithHitCount(2)
            .Execute(null);
    }
}
