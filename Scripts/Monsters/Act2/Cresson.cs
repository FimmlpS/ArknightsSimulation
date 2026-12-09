using System.Collections.Generic;
using System.Linq;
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
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class Cresson : SimulationBossMonster
{
    [SavedProperty]
    public int GridCell { get; set; } = CressonFormation.CenterCell;

    protected override int BaseHp => 380;
    protected override int AscensionHp => 420;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/cresson_enemy.tscn";

    /// <summary>STS2 gates enemy damage/block/special bonuses at Deadly Enemies (A9).</summary>
    private static int Val(int low, int high)
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, high, low);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState("CRESSON_ATTACK", AttackMove,
            new MultiAttackIntent(Val(12, 14), 2), new DebuffIntent());
        var summon = new MoveState("CRESSON_SUMMON", SummonMove,
            new SummonIntent(), new DefendIntent());
        var defend = new MoveState("CRESSON_DEFEND", DefendMove,
            new DefendIntent(), new BuffIntent());

        var branch = new RandomBranchState("CRESSON_BRANCH");
        branch.AddBranch(attack, 0, MoveRepeatType.CanRepeatForever, 4f);
        branch.AddBranch(summon, 0, MoveRepeatType.CanRepeatForever, 2f);
        branch.AddBranch(defend, 0, MoveRepeatType.CanRepeatForever, 1f);

        attack.FollowUpState = branch;
        summon.FollowUpState = branch;
        defend.FollowUpState = branch;

        return new MonsterMoveStateMachine(new MonsterState[] { attack, summon, defend, branch }, attack);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<NonAndExistencePower>(ctx, Creature, 1m, Creature, null);
        foreach (var player in CombatState.Players)
        {
            await PowerCmd.Apply<SpaceStabilityPower>(ctx, player.Creature, 1m, Creature, null);
        }
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        await DamageCmd.Attack(Val(12, 14)).FromMonster(this)
            .WithAttackerAnim("Attack", 1.6f)
            .Execute(null);
        await Cmd.Wait(1.2f);
        await DamageCmd.Attack(Val(12, 14)).FromMonster(this)
            .WithNoAttackerAnim()
            .Execute(null);
        await PowerCmd.Apply<WeakPower>(
            new ThrowingPlayerChoiceContext(), targets, 1m, Creature, null);
    }

    private async Task SummonMove(IReadOnlyList<Creature> targets)
    {
        var occupied = CombatState.Enemies
            .Select(e => e.Monster switch
            {
                Cresson c => c.GridCell,
                CressonNursery n => n.GridCell,
                _ => -1
            })
            .Where(i => i >= 0)
            .ToHashSet();
        var free = Enumerable.Range(0, CressonFormation.Cells.Length)
            .Where(i => !occupied.Contains(i))
            .ToList();

        if (free.Count == 0)
        {
            await PowerCmd.Apply<StrengthPower>(
                new ThrowingPlayerChoiceContext(), Creature, Val(1, 2), Creature, null);
            return;
        }

        var oldCell = GridCell;
        var newCell = Rng.Chaotic.NextItem(free);
        GridCell = newCell;
        CressonFormation.Position(Creature, newCell);

        var ctx = new ThrowingPlayerChoiceContext();
        var creature = await CreatureCmd.Add<CressonNursery>(CombatState);
        if (creature.Monster is CressonNursery nursery)
        {
            nursery.GridCell = oldCell;
            CressonFormation.Position(creature, oldCell);
        }
        await PowerCmd.Apply<MinionPower>(ctx, creature, 1m, Creature, null);
    }

    private async Task DefendMove(IReadOnlyList<Creature> targets)
    {
        await CreatureCmd.GainBlock(Creature, ScaledStat(Val(15, 18)), (ValueProp)0, null);
        await PowerCmd.Apply<StrengthPower>(
            new ThrowingPlayerChoiceContext(), Creature, Val(1, 2), Creature, null);
    }
}
