using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class WoodCrack : SimulationBossMonster
{
    private readonly bool[] _thresholds = [false, false, false];

    protected override int BaseHp => 480;
    protected override int AscensionHp => 520;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/wood_crack_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var first = new MoveState("WC_FIRST", FirstMove,
            new SingleAttackIntent(Scaled(15)), new DebuffIntent());
        var second = new MoveState("WC_SECOND", SecondMove,
            new SingleAttackIntent(Scaled(20)), new DebuffIntent());
        var third = new MoveState("WC_THIRD", ThirdMove,
            new SingleAttackIntent(Scaled(25)), new BuffIntent());
        var fourth = new MoveState("WC_FOURTH", FourthMove,
            new SingleAttackIntent(Scaled(30)), new DefendIntent());

        var branch = new ConditionalBranchState("WC_BRANCH");
        branch.AddState(first, () => Creature.CurrentHp * 100 >= Creature.MaxHp * 80);
        branch.AddState(second, () => Creature.CurrentHp * 100 >= Creature.MaxHp * 50);
        branch.AddState(third, () => Creature.CurrentHp * 100 >= Creature.MaxHp * 20);
        branch.AddState(fourth, () => true);

        first.FollowUpState = branch;
        second.FollowUpState = branch;
        third.FollowUpState = branch;
        fourth.FollowUpState = branch;

        return new MonsterMoveStateMachine(
            new MonsterState[] { first, second, third, fourth, branch }, first);
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        await base.AfterDamageReceived(choiceContext, target, result, props, dealer, cardSource);
        if (target != Creature)
        {
            return;
        }

        var ratio = Creature.MaxHp <= 0 ? 0 : Creature.CurrentHp * 100 / Creature.MaxHp;
        for (var i = 0; i < _thresholds.Length; i++)
        {
            var threshold = 80 - i * 30;
            if (_thresholds[i] || ratio > threshold)
            {
                continue;
            }
            _thresholds[i] = true;
            await CreatureCmd.GainBlock(Creature, Scaled(15), (ValueProp)0, null);
            await PowerCmd.Apply<IntangiblePower>(choiceContext, Creature, 1m, Creature, null);
            await CardPileCmd.AddToCombatAndPreview<Dazed>(
                Creature.CombatState!.Players.Select(p => p.Creature), PileType.Hand, 1, null);
        }
    }

    private async Task FirstMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(15)).FromMonster(this).Execute(null);
        await PowerCmd.Apply<VulnerablePower>(
            new ThrowingPlayerChoiceContext(), targets, Scaled(1), Creature, null);
    }

    private async Task SecondMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(20)).FromMonster(this).Execute(null);
        await PowerCmd.Apply<FrailPower>(
            new ThrowingPlayerChoiceContext(), targets, Scaled(1), Creature, null);
    }

    private async Task ThirdMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(25)).FromMonster(this).Execute(null);
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, Creature, Scaled(2), Creature, null);
        await PowerCmd.Apply<PlatingPower>(ctx, Creature, Scaled(3), Creature, null);
    }

    private async Task FourthMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(30)).FromMonster(this).Execute(null);
        await CreatureCmd.GainBlock(Creature, Scaled(14), (ValueProp)0, null);
    }
}
