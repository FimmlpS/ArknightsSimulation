using System.Collections.Generic;
using System.Reflection;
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

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Dsbasi : SimulationBossMonster
{
    protected override int BaseHp => 216;
    protected override int AscensionHp => 240;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/dsbasi_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("DSBASI_ATTACK", AttackMove,
            new SingleAttackIntent(
                AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 11, 9)));
        attack.FollowUpState = attack;
        return new MonsterMoveStateMachine(new MonsterState[] { attack }, attack);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await ApplyStartPowers(new ThrowingPlayerChoiceContext(), Creature, Creature);
    }

    /// <summary>Applied both by the encounter and when Dsbish summons a new one.</summary>
    public static async Task ApplyStartPowers(PlayerChoiceContext choiceContext, Creature creature,
        Creature? applier)
    {
        await PowerCmd.Apply<ThornsPower>(choiceContext, creature, 1m, applier, null);
        if (AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 1, 0) > 0)
        {
            var ritual = await PowerCmd.Apply<RitualPower>(
                choiceContext, creature, 1m, applier, null);
            // The first-generation Dsbasi sets skipFirst to false, so Ritual begins immediately.
            if (ritual != null)
            {
                typeof(RitualPower)
                    .GetField("_wasJustAppliedByEnemy", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(ritual, false);
            }
        }
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(
                AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 11, 9))
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.5f)
            .Execute(null);
    }
}
