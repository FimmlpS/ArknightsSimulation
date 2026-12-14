using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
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

    /// <summary>0 = next normal move is attack, 1 = attack, 2 = summon.</summary>
    [SavedProperty]
    public int CycleStep { get; set; }

    private const string AttackStateId = "CRESSON_ATTACK";
    private const string SummonStateId = "CRESSON_SUMMON";
    private const string ForcedSummonStateId = "CRESSON_SUMMON_TWICE";

    private sealed class CressonCycleState : MonsterState
    {
        public const string StateId = "CRESSON_CYCLE";
        public override string Id => StateId;
        public override bool ShouldAppearInLogs => false;

        public override string GetNextState(Creature owner, Rng rng)
        {
            return owner.Monster is Cresson cresson
                ? cresson.SelectNextMove(owner)
                : AttackStateId;
        }

        public override void RegisterStates(Dictionary<string, MonsterState> states)
        {
            states.Add(Id, this);
        }
    }

    private static bool HasAliveNursery(Creature owner)
    {
        return owner.CombatState?.Enemies.Any(e =>
            !e.IsDead && e.Monster is CressonNursery) == true;
    }

    /// <summary>
    /// 2 attacks + 1 summon cycle. With no living nursery alive, force the
    /// double-summon intent instead without consuming cycle progress.
    /// </summary>
    private string SelectNextMove(Creature owner)
    {
        if (!HasAliveNursery(owner))
        {
            return ForcedSummonStateId;
        }
        if (CycleStep >= 2)
        {
            CycleStep = 0;
            return SummonStateId;
        }
        CycleStep++;
        return AttackStateId;
    }

    protected override int BaseHp => 380;
    protected override int AscensionHp => 420;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/cresson_enemy.tscn";

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => SimulationBossMonster.BuildAnimator(controller, "Idle", "Die",
            "Attack", "Move_Begin", "Move_End");

    /// <summary>STS2 gates enemy damage/block/special bonuses at Deadly Enemies (A9).</summary>
    private static int Val(int low, int high)
        => AscensionHelper.GetValueIfAscension(AscensionLevel.DeadlyEnemies, high, low);

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var attack = new MoveState(AttackStateId, AttackMove,
            new MultiAttackIntent(Val(12, 14), 2), new DebuffIntent());
        var summon = new MoveState(SummonStateId, SummonMove,
            new SummonIntent(), new DefendIntent());
        var forcedSummon = new MoveState(ForcedSummonStateId, SummonTwiceMove,
            new SummonIntent(), new SummonIntent());
        var cycle = new CressonCycleState();

        attack.FollowUpState = cycle;
        summon.FollowUpState = cycle;
        forcedSummon.FollowUpState = cycle;

        return new MonsterMoveStateMachine(new MonsterState[] { attack, summon, forcedSummon, cycle }, cycle);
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
        Act2BossVfx.RefreshCressonInvincibility(CombatState);
        CressonFormation.BringToFront(Creature);
    }

    private async Task AttackMove(IReadOnlyList<Creature> targets)
    {
        Act2BossVfx.PlayAttackStart(Creature);
        await DamageCmd.Attack(Val(12, 14)).FromMonster(this)
            .WithAttackerAnim("Attack", 1.6f)
            .Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        await Cmd.Wait(1.2f);
        await DamageCmd.Attack(Val(12, 14)).FromMonster(this)
            .WithNoAttackerAnim()
            .Execute(null);
        Act2BossVfx.PlayAttackHitAt(Creature, targets.FirstOrDefault());
        await PowerCmd.Apply<WeakPower>(
            new ThrowingPlayerChoiceContext(), targets, 1m, Creature, null);
    }

    private async Task SummonMove(IReadOnlyList<Creature> targets)
    {
        await SummonOnce();
    }

    private async Task SummonTwiceMove(IReadOnlyList<Creature> targets)
    {
        await SummonOnce();
        // Small gap so the first teleport's Move_End animation/effect reads
        // before the second flash starts, without slowing the turn down.
        await Cmd.Wait(0.3f);
        await SummonOnce();
    }

    private async Task SummonOnce()
    {
        var occupied = CombatState.Enemies
            .Where(e => !e.IsDead)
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
        await CreatureCmd.TriggerAnim(Creature, "Move_Begin", 0.35f);
        Act2BossVfx.PlayMoveBegin(Creature);
        CressonFormation.Position(Creature, newCell);
        await CreatureCmd.TriggerAnim(Creature, "Move_End", 0.35f);
        Act2BossVfx.PlayMoveEnd(Creature);

        var ctx = new ThrowingPlayerChoiceContext();
        var nurseryModel = (CressonNursery)ModelDb.Monster<CressonNursery>().ToMutable();
        nurseryModel.GridCell = oldCell;
        var creature = await CreatureCmd.Add(nurseryModel, CombatState);
        await PowerCmd.Apply<MinionPower>(ctx, creature, 1m, Creature, null);
        CressonFormation.BringToFront(Creature);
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
