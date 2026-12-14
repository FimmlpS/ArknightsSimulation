using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;
using ArknightsSimulation.Scripts.Util;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Empgrd : SimulationBossMonster
{
    private const int LastMoveNone = 0;
    private const int LastMoveRanged = 1;
    private const int LastMoveMelee = 2;
    private const int LastMoveBuff = 3;
    private const int LastMoveSkill = 4;

    private MoveState? _rebirthState;

    /// <summary>The player who exhausted the Black Snow that granted this extra turn.</summary>
    public Creature? HuntTarget { get; set; }

    [SavedProperty]
    public int MoveTimes { get; set; }

    [SavedProperty]
    public int SkillTimes { get; set; }

    [SavedProperty]
    public int Attack01Times { get; set; }

    [SavedProperty]
    public int LastMove { get; set; }

    [SavedProperty]
    public bool HalfDead { get; set; }

    [SavedProperty]
    public bool Awakened { get; set; }

    protected override int BaseHp => 280;
    protected override int AscensionHp => 300;
    protected int HpIncrease => 170;
    protected int HpIncreaseAscension => 200;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/empgrd_enemy.tscn";
    protected override string AttackAnimation => "Attack01";

    private static bool HighAscension
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 1, 0) > 0;

    private int Bulk
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 3, 2);

    private int RecoverMaxHealth
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 30, 20);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
    {
        var idle = new AnimState("Idle", true);
        var dead = new AnimState("Die");
        var attack01 = new AnimState("Attack01") { NextState = idle };
        var attack02 = new AnimState("Attack02") { NextState = idle };
        var skill01 = new AnimState("Skill_01") { NextState = idle };

        // Half-dead collapse: begin once, then hold the loop until the rebirth move ends it.
        var collapseLoop = new AnimState("Skill_02_Loop", true);
        var collapseBegin = new AnimState("Skill_02_Begin") { NextState = collapseLoop };
        var collapseEnd = new AnimState("Skill_02_End") { NextState = idle };

        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Dead", dead);
        animator.AddAnyState("Attack01", attack01);
        animator.AddAnyState("Attack02", attack02);
        animator.AddAnyState("Skill_01", skill01);
        animator.AddAnyState("Skill_02_Begin", collapseBegin);
        animator.AddAnyState("Skill_02_Loop", collapseLoop);
        animator.AddAnyState("Skill_02_End", collapseEnd);
        return animator;
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        if (Attack01Times <= 0)
        {
            Attack01Times = 2;
        }

        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<CountryPower>(ctx, Creature, 1m, Creature, null);
        await PowerCmd.Apply<MoreCollapsePower>(ctx, Creature, 1m, Creature, null);
        await BlackSnowHelper.AddForAllPlayers(CombatState!, PileType.Discard, 2, false);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var ranged = new MoveState("EMP_RANGED", RangedMove,
            new MultiAttackIntent(Attack01(),
                () => System.Math.Max(1, Attack01Times)));
        var melee = new MoveState("EMP_MELEE", MeleeMove,
            new SingleAttackIntent(Attack02()), new DebuffIntent());
        var buff = new MoveState("EMP_BUFF", BuffMove,
            new DefendIntent(), new BuffIntent());
        var skill = new MoveState("EMP_SKILL", SkillMove,
            new SingleAttackIntent(Skill01()), new DebuffIntent());
        var rebirth = new MoveState("EMP_REBIRTH", RebirthMove, new UnknownIntent())
        {
            MustPerformOnceBeforeTransitioning = true
        };
        _rebirthState = rebirth;

        var random = new RandomBranchState("EMP_BRANCH");
        random.AddBranch(ranged, 0, MoveRepeatType.CanRepeatForever,
            () => LastMove != LastMoveRanged ? 35f : 0f);
        random.AddBranch(melee, 0, MoveRepeatType.CanRepeatForever,
            () => LastMove != LastMoveMelee ? 35f : 0f);
        random.AddBranch(buff, 0, MoveRepeatType.CanRepeatForever, () => 30f);

        var phase = new ConditionalBranchState("EMP_PHASE");
        phase.AddState(rebirth, () => HalfDead);
        phase.AddState(skill, () => MoveTimes + 1 >= 6 * (SkillTimes + 1));
        phase.AddState(random, () => true);

        ranged.FollowUpState = phase;
        melee.FollowUpState = phase;
        buff.FollowUpState = phase;
        skill.FollowUpState = phase;
        rebirth.FollowUpState = phase;

        return new MonsterMoveStateMachine(
            new MonsterState[] { ranged, melee, buff, skill, rebirth, random, phase }, phase);
    }

    private static int Attack01()
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 7, 6);

    private static int Attack02()
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 16, 14);

    private static int Skill01()
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 24, 20);

    private int BlockAmount
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, 25, 20);

    /// <summary>
    /// TestSubject-style half-death: the creature actually dies, but MoreCollapse keeps the
    /// corpse in combat, untargetable, until its turn performs the rebirth move.
    /// </summary>
    public override async Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature,
        CardModel? source, bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature != Creature || HalfDead || Awakened)
        {
            return;
        }

        HalfDead = true;
        await CreatureCmd.TriggerAnim(Creature, "Skill_02_Begin", 0.6f);
        await BlackSnowHelper.AddForAllPlayers(CombatState!, PileType.Draw, 2, false);

        if (_rebirthState != null)
        {
            SetMoveImmediate(_rebirthState, forceTransition: true);
        }
    }

    private async Task RangedMove(IReadOnlyList<Creature> targets)
    {
        LastMove = LastMoveRanged;
        MoveTimes++;
        if (HuntTarget is { IsDead: false })
        {
            await CreatureCmd.TriggerAnim(Creature, "Attack01", 0.35f);
            for (var i = 0; i < System.Math.Max(1, Attack01Times); i++)
            {
                if (HuntTarget.IsDead)
                {
                    break;
                }
                await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), HuntTarget,
                    Attack01(), ValueProp.Move, Creature, null, null);
            }
        }
        else
        {
            await DamageCmd.Attack(Attack01()).FromMonster(this)
                .WithAttackerAnim("Attack01", 0.35f)
                .OnlyPlayAnimOnce()
                .WithHitCount(System.Math.Max(1, Attack01Times))
                .Execute(null);
        }
        await EnsureCountry();
    }

    private async Task MeleeMove(IReadOnlyList<Creature> targets)
    {
        LastMove = LastMoveMelee;
        MoveTimes++;
        if (HuntTarget is { IsDead: false })
        {
            await CreatureCmd.TriggerAnim(Creature, "Attack02", 0.7f);
            await CreatureCmd.Damage(new ThrowingPlayerChoiceContext(), HuntTarget,
                Attack02(), ValueProp.Move, Creature, null, null);
            await ApplyMeleeDebuffs(HuntTarget);
        }
        else
        {
            await DamageCmd.Attack(Attack02()).FromMonster(this)
                .WithAttackerAnim("Attack02", 0.7f)
                .Execute(null);
            if (CombatState != null)
            {
                foreach (var player in CombatState.Players)
                {
                    await ApplyMeleeDebuffs(player.Creature);
                }
            }
        }
        await EnsureCountry();
    }

    private async Task BuffMove(IReadOnlyList<Creature> targets)
    {
        LastMove = LastMoveBuff;
        MoveTimes++;
        await CreatureCmd.GainBlock(Creature, ScaledStat(BlockAmount), (ValueProp)0, null);
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, Creature, ScaledStat(Bulk), Creature, null);
        if (HighAscension)
        {
            await PowerCmd.Apply<RegenPower>(ctx, Creature, ScaledStat(Bulk), Creature, null);
        }
        await EnsureCountry();
    }

    private async Task SkillMove(IReadOnlyList<Creature> targets)
    {
        LastMove = LastMoveSkill;
        MoveTimes++;
        SkillTimes++;
        var ctx = new ThrowingPlayerChoiceContext();
        if (HuntTarget is { IsDead: false })
        {
            await CreatureCmd.TriggerAnim(Creature, "Skill_01", 0.95f);
            await CreatureCmd.Damage(ctx, HuntTarget, Skill01(),
                ValueProp.Move, Creature, null, null);
            await PowerCmd.Apply<ScarePower>(ctx, HuntTarget, 1m, Creature, null);
            if (Awakened && HuntTarget.Player != null)
            {
                await BlackSnowHelper.Add(HuntTarget.Player, PileType.Draw, 1, HighAscension);
            }
        }
        else
        {
            await DamageCmd.Attack(Skill01()).FromMonster(this)
                .WithAttackerAnim("Skill_01", 0.95f)
                .Execute(null);
            if (CombatState != null)
            {
                foreach (var player in CombatState.Players)
                {
                    await PowerCmd.Apply<ScarePower>(ctx, player.Creature, 1m, Creature, null);
                }
            }
            if (Awakened)
            {
                await BlackSnowHelper.AddForAllPlayers(
                    CombatState!, PileType.Draw, 1, HighAscension);
            }
        }
        await EnsureCountry();
    }

    private async Task RebirthMove(IReadOnlyList<Creature> targets)
    {
        HalfDead = false;
        Awakened = true;
        var blackSnows = CombatState?.Players.Sum(p => BlackSnowHelper.Count(p)) ?? 0;
        int baseIncrease = (CombatState?.Players.Count() ?? 0) * AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, HpIncreaseAscension, HpIncrease);
        if (blackSnows > 0)
        {
            await CreatureCmd.GainMaxHp(Creature, baseIncrease + blackSnows * RecoverMaxHealth);
        }
        await CreatureCmd.SetCurrentHp(Creature, Creature.MaxHp);
        await CreatureCmd.TriggerAnim(Creature, "Skill_02_End", 0.6f);

        // First-generation rebirth also immediately puts two upgraded Black Snows into discard.
        await BlackSnowHelper.AddForAllPlayers(
            CombatState!, PileType.Discard, 2, upgraded: true);

        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<AltCountryPower>(ctx, Creature, 50m, Creature, null);
        await PowerCmd.Remove<MoreCollapsePower>(Creature);
        Attack01Times++;
        await EnsureCountry();
        Creature.GetPower<CountryPower>()?.ResetCountdown();
    }

    private async Task ApplyMeleeDebuffs(Creature target)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<VulnerablePower>(ctx, target, 1m, Creature, null);
        if (HighAscension)
        {
            await PowerCmd.Apply<FrailPower>(ctx, target, 1m, Creature, null);
        }
        if (Awakened)
        {
            await PowerCmd.Apply<WeakPower>(ctx, target, 1m, Creature, null);
        }
    }

    private async Task EnsureCountry()
    {
        if (Creature.IsDead || Creature.GetPower<CountryPower>() != null)
        {
            return;
        }
        await PowerCmd.Apply<CountryPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }
}
