using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Dsbish : SimulationBossMonster
{
    protected override int BaseHp => 800;
    protected override int AscensionHp => 850;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/dsbish_enemy.tscn";

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => SetupAnimationState(controller, "B_Idle", "B_Die", false, null, false, "B_Skill_2");

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var summon = new MoveState("DSBISH_SUMMON", SummonMove, new SummonIntent());
        var buff = new MoveState("DSBISH_BUFF", BuffMove, new BuffIntent());
        var heal = new MoveState("DSBISH_HEAL", HealMove, new HealIntent(), new DefendIntent());

        var branch = new ConditionalBranchState("DSBISH_BRANCH");
        branch.AddState(summon, () => CombatState.Enemies.Count(e => e.Monster is Dsbasi) < 2);
        branch.AddState(buff, () => true);

        summon.FollowUpState = heal;
        heal.FollowUpState = buff;
        buff.FollowUpState = branch;

        return new MonsterMoveStateMachine(
            new MonsterState[] { summon, buff, heal, branch }, summon);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<HardenedShellPower>(ctx, Creature, Scaled(220), Creature, null);
        await PowerCmd.Apply<DetectPower>(ctx, Creature, 1m, Creature, null);
    }

    private async Task SummonMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        var creature = await CreatureCmd.Add<Dsbasi>(CombatState);
        await PowerCmd.Apply<MinionPower>(ctx, creature, 1m, Creature, null);
    }

    private async Task BuffMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        await PowerCmd.Apply<StrengthPower>(ctx, CombatState.Enemies, Scaled(2), Creature, null);
        await PowerCmd.Apply<ThornsPower>(ctx, CombatState.Enemies, Scaled(2), Creature, null);
    }

    private async Task HealMove(IReadOnlyList<Creature> targets)
    {
        foreach (var ally in CombatState.Enemies.Where(e => !e.IsDead))
        {
            await CreatureCmd.Heal(ally, System.Math.Max(1, ally.MaxHp / 10));
        }
        await CreatureCmd.GainBlock(Creature, Scaled(20), (ValueProp)0, null);
    }
}
