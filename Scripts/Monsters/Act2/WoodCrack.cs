using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class WoodCrack : SimulationBossMonster
{
    [SavedProperty]
    public int ThresholdMask { get; set; }

    protected override int BaseHp => 480;
    protected override int AscensionHp => 520;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/wood_crack_enemy.tscn";

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await PowerCmd.Apply<WoodCrackThresholdPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
        Act2BossVfx.SetHpRatio(Creature);
    }

    /// <summary>STS2 gates enemy damage/block/special bonuses at Deadly Enemies (A9).</summary>
    private static int Val(int low, int high)
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, high, low);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var first = new MoveState("WC_FIRST", FirstMove,
            new SingleAttackIntent(Val(13, 15)), new DebuffIntent());
        var second = new MoveState("WC_SECOND", SecondMove,
            new SingleAttackIntent(Val(17, 20)), new DebuffIntent());
        var third = new MoveState("WC_THIRD", ThirdMove,
            new SingleAttackIntent(Val(22, 25)), new BuffIntent());
        var fourth = new MoveState("WC_FOURTH", FourthMove,
            new SingleAttackIntent(Val(26, 30)), new DefendIntent());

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
        var thresholds = new[] { 80, 50, 25 };
        var triggered = false;
        for (var i = 0; i < thresholds.Length; i++)
        {
            var bit = 1 << i;
            if ((ThresholdMask & bit) != 0 || ratio > thresholds[i])
            {
                continue;
            }
            ThresholdMask |= bit;
            triggered = true;
            await CreatureCmd.GainBlock(Creature, ScaledStat(Val(13, 15)), (ValueProp)0, null);
            await PowerCmd.Apply<IntangiblePower>(choiceContext, Creature, 1m, Creature, null);
            Act2BossVfx.SetInvincible(Creature, true);
            await CardPileCmd.AddToCombatAndPreview<Dazed>(
                Creature.CombatState!.Players.Select(p => p.Creature), PileType.Hand, 1, null);
        }
        Act2BossVfx.SetHpRatio(Creature);
        if (triggered)
        {
            Act2BossVfx.PlayDiffusion(Creature);
        }
    }

    private async Task FirstMove(IReadOnlyList<Creature> targets)
    {
        Act2BossVfx.PlayDiffusion(Creature);
        Act2BossVfx.PlayAttackStart(Creature);
        await DamageCmd.Attack(Val(13, 15)).FromMonster(this).WithAttackerAnim("Attack", 1.6f).Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        await PowerCmd.Apply<VulnerablePower>(
            new ThrowingPlayerChoiceContext(), targets, ScaledStat(1), Creature, null);
    }

    private async Task SecondMove(IReadOnlyList<Creature> targets)
    {
        Act2BossVfx.PlayDiffusion(Creature);
        Act2BossVfx.PlayAttackStart(Creature);
        await DamageCmd.Attack(Val(17, 20)).FromMonster(this).WithAttackerAnim("Attack", 1.6f).Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        await PowerCmd.Apply<FrailPower>(
            new ThrowingPlayerChoiceContext(), targets, ScaledStat(1), Creature, null);
    }

    private async Task ThirdMove(IReadOnlyList<Creature> targets)
    {
        Act2BossVfx.PlayDiffusion(Creature);
        Act2BossVfx.PlayAttackStart(Creature);
        await DamageCmd.Attack(Val(22, 25)).FromMonster(this).WithAttackerAnim("Attack", 1.6f).Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, Creature, ScaledStat(Val(2, 3)), Creature, null);
        await PowerCmd.Apply<PlatingPower>(ctx, Creature, ScaledStat(Val(3, 4)), Creature, null);
    }

    private async Task FourthMove(IReadOnlyList<Creature> targets)
    {
        Act2BossVfx.PlayDiffusion(Creature);
        Act2BossVfx.PlayAttackStart(Creature);
        await DamageCmd.Attack(Val(26, 30)).FromMonster(this).WithAttackerAnim("Attack", 1.6f).Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        await CreatureCmd.GainBlock(Creature, ScaledStat(Val(12, 14)), (ValueProp)0, null);
    }

    public override Task AfterSideTurnEndLate(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Enemy && participants.Contains(Creature))
        {
            Act2BossVfx.SetInvincible(Creature, Creature.GetPower<IntangiblePower>() != null);
        }
        return base.AfterSideTurnEndLate(choiceContext, side, participants);
    }

    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature,
        CardModel? source, bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature == Creature)
        {
            Act2BossVfx.PlayDeath(Creature);
        }
        return base.AfterDeath(choiceContext, creature, source, wasRemovalPrevented, deathAnimLength);
    }
}
