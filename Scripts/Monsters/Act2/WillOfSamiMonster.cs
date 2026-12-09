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
    private const int BaseHp = 430;
    private const int AscensionHp = 460;
    private const int IceDamage = 5;
    private const int IceDamageAscension = 6;
    private const int BlockAmount = 12;
    private const int BlockAscension = 16;
    private const int Coldness = 16;
    private const int GrowthStart = 3;
    private const int GrowthStartAscension = 6;

    private int _growthDamage;
    [SavedProperty]
    public bool UsedSami { get; set; }

    public override bool HasDeathSfx => false;

    public override int MinInitialHp =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionHp, BaseHp);

    public override int MaxInitialHp => MinInitialHp;

    public override string? CustomVisualPath =>
        "res://ArknightsSimulation/scenes/will_of_sami_enemy.tscn";

    public override NCreatureVisuals? CreateCustomVisuals()
        => NodeFactory<NCreatureVisuals>.CreateFromScene(CustomVisualPath!);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => SimulationBossMonster.BuildAnimator(controller, "Idle", "Die", "Attack");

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
        _growthDamage = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, GrowthStartAscension, GrowthStart);

        var iceThorn = new MoveState("ICE_THORN", IceThornMove,
            new MultiAttackIntent(iceDamage, 6), new StatusIntent(3));
        var growth = new MoveState("GROWTH", GrowthMove, new SingleAttackIntent(() => _growthDamage));
        var defend = new MoveState("DEFEND", _ => DefendMove(block), new DefendIntent());
        var phaseTwo = new MoveState("PHASE_TWO", PhaseTwoMove, new BuffIntent(), new HiddenIntent());

        var random = new RandomBranchState("BRANCH");
        random.AddBranch(iceThorn, 0, MoveRepeatType.CanRepeatForever, 3f);
        random.AddBranch(growth, 0, MoveRepeatType.CanRepeatForever, 2f);
        random.AddBranch(defend, 0, MoveRepeatType.CanRepeatForever, 1f);

        var phase = new ConditionalBranchState("PHASE_CHECK");
        phase.AddState(phaseTwo, () => !UsedSami && Creature.CurrentHp * 2 < Creature.MaxHp);
        phase.AddState(random, () => true);

        iceThorn.FollowUpState = phase;
        growth.FollowUpState = phase;
        defend.FollowUpState = phase;
        phaseTwo.FollowUpState = random;

        return new MonsterMoveStateMachine(
            new MonsterState[] { iceThorn, growth, defend, phaseTwo, random, phase }, defend);
    }

    private async Task IceThornMove(IReadOnlyList<Creature> targets)
    {
        var damage = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, IceDamageAscension, IceDamage);
        await DamageCmd.Attack(damage)
            .FromMonster(this)
            .WithNoAttackerAnim()
            .WithHitCount(6)
            .Execute(null);
        await Cmd.Wait(0.3f);
        await CardPileCmd.AddToCombatAndPreview<Dazed>(
            CombatState.Players.Select(p => p.Creature), PileType.Hand, 3, null);
    }

    private async Task GrowthMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(_growthDamage)
            .FromMonster(this)
            .WithAttackerAnim("Attack", 0.4f)
            .Execute(null);
        _growthDamage = Math.Min(63, _growthDamage + 4);
        ResetColdness();
    }

    private async Task DefendMove(int block)
    {
        await CreatureCmd.GainBlock(Creature, block, (ValueProp)0, null);
    }

    private async Task PhaseTwoMove(IReadOnlyList<Creature> targets)
    {
        UsedSami = true;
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
}
