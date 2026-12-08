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
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Monsters.Act2;

public sealed class CressonNursery : SimulationBossMonster
{
    public int GridCell { get; set; } = -1;

    public override bool ShouldFadeAfterDeath => false;

    protected override int BaseHp => 40;
    protected override int AscensionHp => 44;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/cresson_enemy.tscn";

    public override float DeathAnimLengthOverride => 0.05f;

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller) => null;

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var move = new MoveState("NURSERY_BUFF", BuffMove, new BuffIntent(), new DefendIntent());
        move.FollowUpState = move;
        return new MonsterMoveStateMachine(new MonsterState[] { move }, move);
    }

    public override async Task BeforeCombatStart()
    {
        await base.BeforeCombatStart();
        await PowerCmd.Apply<MinionPower>(
            new ThrowingPlayerChoiceContext(), Creature, 1m, Creature, null);
    }

    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature,
        CardModel? source, bool wasRemovalPrevented, float deathAnimLength)
    {
        if (creature == Creature)
        {
            var node = NCombatRoom.Instance?.GetCreatureNode(creature);
            if (node != null)
            {
                node.Visible = false;
            }
        }
        return Task.CompletedTask;
    }

    private async Task BuffMove(IReadOnlyList<Creature> targets)
    {
        var boss = CombatState.Enemies.FirstOrDefault(e => e.Monster is Cresson);
        if (boss != null)
        {
            var ctx = new ThrowingPlayerChoiceContext();
            await PowerCmd.Apply<StrengthPower>(ctx, boss, Scaled(2), Creature, null);
            await CreatureCmd.GainBlock(boss, Scaled(6), (ValueProp)0, null);
        }
        else
        {
            await CreatureCmd.GainBlock(Creature, Scaled(6), (ValueProp)0, null);
        }
    }
}
