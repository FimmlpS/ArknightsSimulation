using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Smephi : SimulationBossMonster
{
    [SavedProperty]
    public bool Slept { get; set; }

    [SavedProperty]
    public bool Rebirthed { get; set; }

    [SavedProperty]
    public int TurnCycle { get; set; }

    private MoveState? _sleepMove;

    protected override int BaseHp => 600;
    protected override int AscensionHp => 640;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/smephi_enemy.tscn";

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        var idle = new AnimState("Idle", true);
        var dead = new AnimState("Die");
        var attack = new AnimState("Attack") { NextState = idle };
        var skill = new AnimState("Skill") { NextState = idle };
        var skill2 = new AnimState("Skill_2") { NextState = idle };

        // First-generation rebirth: play Idle_2_begin once, then stay in the fallen loop
        // until the rebirth move plays Idle_2_end.
        var sleepLoop = new AnimState("Idle_2_loop", true);
        var sleepBegin = new AnimState("Idle_2_begin") { NextState = sleepLoop };
        var sleepEnd = new AnimState("Idle_2_end") { NextState = idle };

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Dead", dead);
        animator.AddAnyState("Attack", attack);
        animator.AddAnyState("Skill", skill);
        animator.AddAnyState("Skill_2", skill2);
        animator.AddAnyState("Idle_2_begin", sleepBegin);
        animator.AddAnyState("Idle_2_loop", sleepLoop);
        animator.AddAnyState("Idle_2_end", sleepEnd);
        return animator;
    }

    private int AttackDamage => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, Slept ? 36 : 30, Slept ? 30 : 24);

    private int BlockAmount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 15, 12);

    private int HealAmount => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 30, 24);

    private bool SummonedAlive
        => CombatState != null && CombatState.Enemies.Any(
            e => (e.Monster is Rager || e.Monster is Rageth) && !e.IsDead);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("SMEPHI_ATTACK", AttackMove,
            new SingleAttackIntent(() => AttackDamage));
        var defend = new MoveState("SMEPHI_DEFEND", DefendMove,
            new DefendIntent(), new HealIntent());
        var debuff = new MoveState("SMEPHI_DEBUFF", DebuffMove, new DebuffIntent());
        var sleep = new MoveState("SMEPHI_SLEEP", SleepMove, new UnknownIntent());
        _sleepMove = sleep;

        var random = new RandomBranchState("SMEPHI_BRANCH");
        random.AddBranch(debuff, 0, MoveRepeatType.CanRepeatForever,
            () => TurnCycle == 0 ? 100f : 0f);
        random.AddBranch(defend, 0, MoveRepeatType.CanRepeatForever,
            () => TurnCycle != 0 && SummonedAlive ? 50f : 0f);
        random.AddBranch(attack, 0, MoveRepeatType.CanRepeatForever,
            () => TurnCycle != 0 ? 50f : 0f);

        var phase = new ConditionalBranchState("SMEPHI_PHASE");
        phase.AddState(sleep, () => Slept && !Rebirthed);
        phase.AddState(random, () => true);

        attack.FollowUpState = phase;
        defend.FollowUpState = phase;
        debuff.FollowUpState = phase;
        sleep.FollowUpState = phase;

        return new MonsterMoveStateMachine(
            new MonsterState[] { attack, defend, debuff, sleep, random, phase }, phase);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<DustReleasePower>(ctx, Creature, 1m, Creature, null);
        await PowerCmd.Apply<SleepPower>(ctx, Creature, 1m, Creature, null);
    }

    public override bool ShouldDie(Creature creature)
        => creature != Creature || Slept;

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Creature || Slept)
        {
            return;
        }

        Slept = true;
        Rebirthed = false;
        TurnCycle = 0;
        var ctx = new ThrowingPlayerChoiceContext();

        await CreatureCmd.SetCurrentHp(Creature, Creature.MaxHp / 4);
        await CreatureCmd.TriggerAnim(Creature, "Idle_2_begin", 0.6f);
        await PowerCmd.Remove<DustReleasePower>(Creature);
        foreach (var power in Creature.Powers.Where(p => p.Type == PowerType.Debuff).ToList())
        {
            await PowerCmd.Remove(power);
        }

        await PowerCmd.Apply<IntangiblePower>(ctx, Creature, 4m, Creature, null);
        await PowerCmd.Apply<StartRegeneratePower>(
            ctx, Creature, Creature.MaxHp / 4, Creature, null);

        foreach (var player in CombatState!.Players)
        {
            await PowerCmd.Apply<WeakPower>(ctx, player.Creature, 99m, Creature, null);
            await PowerCmd.Apply<VulnerablePower>(ctx, player.Creature, 99m, Creature, null);
            await PowerCmd.Apply<FrailPower>(ctx, player.Creature, 99m, Creature, null);
        }

        await SummonAdds(ctx);
        if (_sleepMove != null)
        {
            SetMoveImmediate(_sleepMove, forceTransition: true);
        }

        SimulationBgm.Play("smephi2.ogg");
    }

    private async Task SummonAdds(PlayerChoiceContext ctx)
    {
        if (CombatState == null)
        {
            return;
        }

        var rager = await CreatureCmd.Add<Rager>(CombatState, "slot1");
        await Rager.ApplyStartPowers(ctx, rager, Creature);
        await PowerCmd.Apply<StartRegeneratePower>(ctx, rager, rager.MaxHp / 4, Creature, null);

        var rageth = await CreatureCmd.Add<Rageth>(CombatState, "slot2");
        await Rageth.ApplyStartPowers(ctx, rageth, Creature);
        await PowerCmd.Apply<StartRegeneratePower>(ctx, rageth, rageth.MaxHp / 4, Creature, null);
    }

    private async Task Rebirth(PlayerChoiceContext ctx)
    {
        Rebirthed = true;
        TurnCycle = 0;
        await CreatureCmd.TriggerAnim(Creature, "Idle_2_end", 0.5f);
        await PowerCmd.Remove<IntangiblePower>(Creature);
        await PowerCmd.Remove<StartRegeneratePower>(Creature);
        await PowerCmd.Remove<SleepPower>(Creature);

        if (CombatState != null)
        {
            foreach (var ally in CombatState.Enemies.Where(e => e != Creature && !e.IsDead).ToList())
            {
                await PowerCmd.Remove<StartRegeneratePower>(ally);
            }
        }

        var dust = await PowerCmd.Apply<DustReleasePower>(ctx, Creature, 1m, Creature, null);
        dust?.Configure(stronger: true);
    }

    private async Task SleepMove(IReadOnlyList<Creature> targets)
    {
        var intangible = Creature.GetPower<IntangiblePower>();
        if (intangible == null || intangible.Amount <= 1 || !SummonedAlive)
        {
            await Rebirth(new ThrowingPlayerChoiceContext());
            return;
        }

        await CreatureCmd.TriggerAnim(Creature, "Idle_2_loop", 0.3f);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(AttackDamage).FromMonster(this)
            .WithAttackerAnim("Attack", 1.4f)
            .Execute(null);
        AdvanceTurn();
    }

    private async Task DebuffMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        await CreatureCmd.TriggerAnim(Creature, "Skill_2", 0.3f);
        foreach (var player in CombatState!.Players)
        {
            await PowerCmd.Apply<WeakPower>(ctx, player.Creature, 1m, Creature, null);
        }

        var duration = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, 3, 2);
        var toxic = await PowerCmd.Apply<ToxicPower>(
            ctx, Creature, duration, Creature, null);
        toxic?.Configure(Slept, justApplied: true);
        AdvanceTurn();
    }

    private async Task DefendMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.TriggerAnim(Creature, "Skill", 0.3f);
        if (CombatState != null)
        {
            foreach (var ally in CombatState.Enemies.Where(e => !e.IsDead).ToList())
            {
                var amount = ally.Monster is Rager || ally.Monster is Rageth
                    ? HealAmount * 3
                    : HealAmount;
                await CreatureCmd.Heal(ally, amount);
            }
        }

        await CreatureCmd.GainBlock(Creature, BlockAmount, (ValueProp)0, null);
        AdvanceTurn();
    }

    private void AdvanceTurn() => TurnCycle = (TurnCycle + 1) % 3;
}
