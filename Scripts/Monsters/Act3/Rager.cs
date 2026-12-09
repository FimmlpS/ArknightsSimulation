using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Rager : SimulationBossMonster
{
    protected override int BaseHp => 480;
    protected override int AscensionHp => 500;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/rager_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("RAGER_ATTACK", AttackMove,
            new SingleAttackIntent(
                AscensionHelper.GetValueIfAscension(
                    AscensionLevel.DeadlyEnemies, 20, 18)));
        attack.FollowUpState = attack;
        return new MonsterMoveStateMachine(new MonsterState[] { attack }, attack);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await ApplyStartPowers(new ThrowingPlayerChoiceContext(), Creature, Creature);
    }

    public static async Task ApplyStartPowers(PlayerChoiceContext choiceContext, Creature creature,
        Creature? applier)
    {
        await PowerCmd.Apply<MinionPower>(choiceContext, creature, 1m, applier, null);
        var blood = await PowerCmd.Apply<LiveBloodPower>(
            choiceContext, creature, 1m, applier, null);
        blood?.Configure(special: true);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(
                AscensionHelper.GetValueIfAscension(
                    AscensionLevel.DeadlyEnemies, 20, 18))
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.5f)
            .Execute(null);
    }
}
