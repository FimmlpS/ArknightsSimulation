using System.Collections.Generic;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class SamiWarSoldier : SimulationBossMonster
{
    /// <summary>First soldier starts with Attack, the second with Buff/Defend.</summary>
    [SavedProperty]
    public bool StartWithAttack { get; set; }

    protected override int BaseHp => 80;
    protected override int AscensionHp => 80;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/sami_war_soldier_enemy.tscn";

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => BuildAnimator(controller, "Idle", "Die", "Attack_A", "Attack_B");

    // Roughly 37% lower than the old 4/5 attack and 2/4 strength values.
    private static int AttackValue => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 3);

    private static int StrengthValue => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 3, 1);

    private static int PlatingValue => AscensionHelper.GetValueIfAscension(
        AscensionLevel.DeadlyEnemies, 4, 2);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var buff = new MoveState("SOLDIER_BUFF", BuffMove, new BuffIntent(), new DefendIntent());
        var attack = new MoveState("SOLDIER_ATTACK", AttackMove,
            new MultiAttackIntent(AttackValue, 2));

        buff.FollowUpState = attack;
        attack.FollowUpState = buff;

        // Vanilla slot-based opening (same pattern as Exoskeleton/Myte): the
        // left add opens with Attack, the right add opens with Buff/Defend.
        var opening = new ConditionalBranchState("SOLDIER_OPENING");
        opening.AddState(attack, OpensWithAttack);
        opening.AddState(buff, () => !OpensWithAttack());
        return new MonsterMoveStateMachine(new MonsterState[] { opening, buff, attack }, opening);
    }


    private bool OpensWithAttack()
    {
        string? slot = Creature?.SlotName;
        if (slot == "slot1") return true;
        if (slot == "slot2") return false;
        return StartWithAttack;
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await PowerCmd.Apply<MinionPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }

    private async Task BuffMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, Creature, ScaledStat(StrengthValue), Creature, null);
        await PowerCmd.Apply<PlatingPower>(ctx, Creature, ScaledStat(PlatingValue), Creature, null);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(AttackValue)
            .FromMonster(this)
            .WithAttackerAnim("Attack_A", 0.9f)
            .Execute(null);
        await DamageCmd.Attack(AttackValue)
            .FromMonster(this)
            .WithAttackerAnim("Attack_B", 0.8f)
            .Execute(null);
    }
}
