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
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Smephi : SimulationBossMonster
{
    private bool _slept;

    protected override int BaseHp => 620;
    protected override int AscensionHp => 660;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/smephi_enemy.tscn";

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("SMEPHI_ATTACK", AttackMove,
            new SingleAttackIntent(Scaled(26)), new StatusIntent(1));
        var debuff = new MoveState("SMEPHI_DEBUFF", DebuffMove,
            new DebuffIntent(), new StatusIntent(1));
        var defend = new MoveState("SMEPHI_DEFEND", DefendMove,
            new DefendIntent(), new HealIntent());

        var branch = new RandomBranchState("SMEPHI_BRANCH");
        branch.AddBranch(attack, 0, MoveRepeatType.CanRepeatForever, 3f);
        branch.AddBranch(debuff, 0, MoveRepeatType.CanRepeatForever, 2f);
        branch.AddBranch(defend, 0, MoveRepeatType.CanRepeatForever, 1f);

        attack.FollowUpState = branch;
        debuff.FollowUpState = branch;
        defend.FollowUpState = branch;

        return new MonsterMoveStateMachine(new MonsterState[] { attack, debuff, defend, branch }, attack);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await PowerCmd.Apply<DustReleasePower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }

    public override bool ShouldDie(Creature creature)
    {
        return creature != Creature || _slept;
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        _slept = true;
        ArknightsSimulation.Scripts.Simulation.SimulationBgm.Play("smephi2.ogg");
        await CreatureCmd.SetCurrentHp(Creature, Creature.MaxHp / 4);
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<IntangiblePower>(ctx, Creature, 2m, Creature, null);
        await Summon<Rager>(ctx);
        await Summon<Rageth>(ctx);
    }

    private async Task Summon<T>(PlayerChoiceContext ctx) where T : SimulationBossMonster
    {
        var creature = await CreatureCmd.Add<T>(CombatState);
        await PowerCmd.Apply<MinionPower>(ctx, creature, 1m, Creature, null);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Scaled(26)).FromMonster(this).Execute(null);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            Creature.CombatState!.Players.Select(p => p.Creature), PileType.Discard, 1, null);
    }

    private async Task DebuffMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<WeakPower>(ctx, targets, 1m, Creature, null);
        await PowerCmd.Apply<FrailPower>(ctx, targets, 1m, Creature, null);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            Creature.CombatState!.Players.Select(p => p.Creature), PileType.Hand, 1, null);
    }

    private async Task DefendMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.GainBlock(Creature, Scaled(12), (ValueProp)0, null);
        await CreatureCmd.Heal(Creature, Scaled(24));
    }
}
