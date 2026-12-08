using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Cards.Status;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Empgrd : SimulationBossMonster
{
    private bool _revived;

    protected override int BaseHp => 540;
    protected override int AscensionHp => 580;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/empgrd_enemy.tscn";
    protected override string AttackAnimation => "Attack01";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var block = new MoveState("EMP_BLOCK", BlockMove, new DefendIntent(), new BuffIntent());
        var ranged = new MoveState("EMP_RANGED", RangedMove,
            new MultiAttackIntent(Scaled(7), 2), new StatusIntent(2));
        var melee = new MoveState("EMP_MELEE", MeleeMove,
            new SingleAttackIntent(Scaled(16)), new DebuffIntent());
        var skill = new MoveState("EMP_SKILL", SkillMove,
            new SingleAttackIntent(Scaled(22)), new StatusIntent(2));

        var branch = new RandomBranchState("EMP_BRANCH");
        branch.AddBranch(ranged, 0, MoveRepeatType.CanRepeatForever, 4f);
        branch.AddBranch(melee, 0, MoveRepeatType.CanRepeatForever, 3f);
        branch.AddBranch(block, 0, MoveRepeatType.CanRepeatForever, 1f);
        branch.AddBranch(skill, 0, MoveRepeatType.CanRepeatForever, 1f);

        block.FollowUpState = branch;
        ranged.FollowUpState = branch;
        melee.FollowUpState = branch;
        skill.FollowUpState = branch;

        return new MonsterMoveStateMachine(
            new MonsterState[] { block, ranged, melee, skill, branch }, block);
    }

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext,
        MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        await base.AfterPlayerTurnStart(choiceContext, player);
        if (Creature.IsDead)
        {
            return;
        }
        await CardPileCmd.AddToCombatAndPreview<BlackSnowCard>(
            player.Creature, PileType.Discard, 1, null);
    }

    public override bool ShouldDie(Creature creature)
    {
        return creature != Creature || _revived;
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        _revived = true;
        await CreatureCmd.SetCurrentHp(Creature, Creature.MaxHp / 2);
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, Creature, Scaled(3), Creature, null);
        await PowerCmd.Apply<IntangiblePower>(ctx, Creature, 1m, Creature, null);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            Creature.CombatState!.Players.Select(p => p.Creature), PileType.Draw, 2, null);
    }

    private async Task RangedMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(7)).FromMonster(this).WithHitCount(2).Execute(null);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            Creature.CombatState!.Players.Select(p => p.Creature), PileType.Discard, 2, null);
    }

    private async Task MeleeMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(16)).FromMonster(this).Execute(null);
        await PowerCmd.Apply<VulnerablePower>(
            new ThrowingPlayerChoiceContext(), targets, 1m, Creature, null);
    }

    private async Task BlockMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.GainBlock(Creature, Scaled(18), (ValueProp)0, null);
        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), Creature, Scaled(2), Creature, null);
    }

    private async Task SkillMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(22)).FromMonster(this).Execute(null);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            Creature.CombatState!.Players.Select(p => p.Creature), PileType.Hand, 2, null);
    }
}
