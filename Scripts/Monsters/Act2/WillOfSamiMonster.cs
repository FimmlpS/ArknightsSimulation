using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class WillOfSamiMonster : CustomMonsterModel
{
    private const int LastMoveDefend = 0;
    private const int LastMoveIceThorn = 1;
    private const int LastMoveGrowth = 2;
    private const int BaseHp = 430;
    private const int AscensionHp = 460;
    private const int IceDamage = 5;
    private const int IceDamageAscension = 6;
    private const int BlockAmount = 12;
    private const int BlockAscension = 16;
    private const int Coldness = 16;
    private const int GrowthStart = 18;
    private const int GrowthIncrease = 6;
    private const int GrowthIncreaseAscension = 8;

    private int _growthDamage;
    [SavedProperty]
    public bool UsedSami { get; set; }

    [SavedProperty]
    public int LastMoveKind { get; set; }

    public override bool HasDeathSfx => false;

    public override int MinInitialHp =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionHp, BaseHp);

    public override int MaxInitialHp => MinInitialHp;

    public override string? CustomVisualPath =>
        "res://ArknightsSimulation/scenes/will_of_sami_enemy.tscn";

    public override NCreatureVisuals? CreateCustomVisuals()
        => NodeFactory<NCreatureVisuals>.CreateFromScene(CustomVisualPath!);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => SimulationBossMonster.BuildAnimator(controller, "Idle", "Die",
            "Attack", "Skill_01_Begin", "Skill_01_End", "Skill_02");

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<ColdnessPower>(ctx, Creature, Coldness, Creature, null);
        await PowerCmd.Apply<SamiWillPower>(ctx, Creature, 1m, Creature, null);
    }

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var iceDamage = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, IceDamageAscension, IceDamage);
        var block = SimulationScaling.ScaleStat(
            AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, BlockAscension, BlockAmount),
            RoomType.Boss);
        _growthDamage = GrowthStart;

        var iceThorn = new MoveState("ICE_THORN", IceThornMove,
            new MultiAttackIntent(iceDamage, 4), new StatusIntent(3));
        var growth = new MoveState("GROWTH", GrowthMove, new SingleAttackIntent(() => _growthDamage));
        var defend = new MoveState("DEFEND", _ => DefendMove(block), new DefendIntent());
        var phaseTwo = new MoveState("PHASE_TWO", PhaseTwoMove, new BuffIntent(), new HiddenIntent());

        // Fixed cycle: Defend -> Ice Thorn -> Growth -> Defend ...
        var phase = new ConditionalBranchState("PHASE_CHECK");
        phase.AddState(phaseTwo, () => !UsedSami && Creature.CurrentHp * 2 < Creature.MaxHp);
        phase.AddState(iceThorn, () => LastMoveKind == LastMoveDefend);
        phase.AddState(growth, () => LastMoveKind == LastMoveIceThorn);
        phase.AddState(defend, () => LastMoveKind == LastMoveGrowth);
        phase.AddState(iceThorn, () => true);

        iceThorn.FollowUpState = phase;
        growth.FollowUpState = phase;
        defend.FollowUpState = phase;
        phaseTwo.FollowUpState = phase;

        return new MonsterMoveStateMachine(
            new MonsterState[] { iceThorn, growth, defend, phaseTwo, phase }, defend);
    }

    private async Task IceThornMove(IReadOnlyList<Creature> targets)
    {
        LastMoveKind = LastMoveIceThorn;
        var damage = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, IceDamageAscension, IceDamage);
        Act2BossVfx.PlaySkillStart(Creature);
        // Cast the ice spikes over every player while Skill_01_Begin plays;
        // the multi-hit damage then lands under the already-visible spikes.
        foreach (var target in targets)
        {
            Act2BossVfx.PlaySkillHitAt(Creature, target);
        }
        await DamageCmd.Attack(damage)
            .FromMonster(this)
            .WithAttackerAnim("Skill_01_Begin", 1.0f)
            .WithHitCount(4)
            .Execute(null);
        await CreatureCmd.TriggerAnim(Creature, "Skill_01_End", 0.35f);
        await Cmd.Wait(0.3f);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            CombatState.Players.Select(p => p.Creature), PileType.Hand, 3, null);
    }

    private async Task GrowthMove(IReadOnlyList<Creature> targets)
    {
        LastMoveKind = LastMoveGrowth;
        Act2BossVfx.PlayAttackStart(Creature);
        await DamageCmd.Attack(_growthDamage)
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.4f)
            .Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        _growthDamage = Math.Min(63, _growthDamage + AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, GrowthIncreaseAscension, GrowthIncrease));
        ResetColdness();
    }

    private async Task DefendMove(int block)
    {
        LastMoveKind = LastMoveDefend;
        await CreatureCmd.GainBlock(Creature, block, (ValueProp)0, null);
    }

    private async Task PhaseTwoMove(IReadOnlyList<Creature> targets)
    {
        UsedSami = true;
        await CreatureCmd.TriggerAnim(Creature, "Skill_02", 1.0f);
        Act2BossVfx.PlayPhaseTwo(Creature);
        await PowerCmd.Remove<SamiWillPower>(Creature);
        ResetColdness();
        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), Creature, 2m, Creature, null);
        await CreatureCmd.Heal(Creature, Math.Max(1, Creature.MaxHp / 4));
    }

    private void ResetColdness()
    {
        if (Creature.GetPower<ColdnessPower>() is { } coldness)
        {
            coldness.SetAmount(Coldness);
        }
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
