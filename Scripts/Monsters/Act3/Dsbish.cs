using System.Reflection;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Monsters.Act3;

public sealed class Dsbish : SimulationBossMonster
{
    [SavedProperty]
    public bool MustEvolve { get; set; }

    protected override int BaseHp => 900;
    protected override int AscensionHp => 1000;
    protected override string VisualScene =>
        "res://ArknightsSimulation/scenes/dsbish_enemy.tscn";

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => BuildAnimator(controller, "B_Idle", "B_Die", "B_Skill_2");

    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var summon = new MoveState("DSBISH_SUMMON", SummonMove, new SummonIntent());
        var heal = new MoveState("DSBISH_HEAL", HealMove, new DefendIntent(), new BuffIntent());
        var evolve = new MoveState("DSBISH_BUFF", EvolveMove, new BuffIntent());

        var branch = new ConditionalBranchState("DSBISH_BRANCH");
        branch.AddState(summon, () => CountAdds() == 0);
        branch.AddState(heal, () => !MustEvolve);
        branch.AddState(evolve, () => true);

        summon.FollowUpState = branch;
        heal.FollowUpState = branch;
        evolve.FollowUpState = branch;

        return new MonsterMoveStateMachine(new MonsterState[] { summon, heal, evolve, branch }, branch);
    }

    public override async Task AfterAddedToRoom()
    {
        await base.AfterAddedToRoom();
        var ctx = new ThrowingPlayerChoiceContext();
        //await PowerCmd.Apply<EvolutionShellPower>(ctx, Creature, 300m, Creature, null);
        await PowerCmd.Apply<HardenedShellPower>(ctx, Creature, 250m, Creature, null);
        await PowerCmd.Apply<DetectPower>(ctx, Creature, 1m, Creature, null);
    }

    private int CountAdds()
        => CombatState == null
            ? 0
            : CombatState.Enemies.Count(e => e.Monster is Dsbasi && !e.IsDead);

    private async Task SummonMove(IReadOnlyList<Creature> targets)
    {
        var ctx = new ThrowingPlayerChoiceContext();
        if (CombatState == null)
        {
            return;
        }

        for (var i = 0; i < 2; i++)
        {
            var creature = await CreatureCmd.Add<Dsbasi>(
                CombatState, i == 0 ? "slot1" : "slot2");
            await Dsbasi.ApplyStartPowers(ctx, creature, Creature);
        }
    }

    private async Task HealMove(IReadOnlyList<Creature> targets)
    {
        if (CombatState == null)
        {
            return;
        }

        await CreatureCmd.TriggerAnim(Creature, "B_Skill_2", 0.5f);
        var strength = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, 3, 2);
        if (CountAdds() == 0)
        {
            await CreatureCmd.GainMaxHp(Creature, 160m);
            await CreatureCmd.GainBlock(Creature, 160m, (ValueProp)0, null);
            return;
        }

        MustEvolve = true;
        var lost = (int)(Creature.MaxHp * 0.1m);
        await CreatureCmd.SetCurrentHp(Creature, System.Math.Max(1, Creature.CurrentHp - lost));
        var ctx = new ThrowingPlayerChoiceContext();
        foreach (var ally in CombatState.Enemies.Where(e => e != Creature && !e.IsDead).ToList())
        {
            await CreatureCmd.GainMaxHp(ally, lost);
            await PowerCmd.Apply<StrengthPower>(ctx, ally, strength, Creature, null);
        }
    }

    private async Task EvolveMove(IReadOnlyList<Creature> targets)
    {
        if (CombatState == null)
        {
            return;
        }

        MustEvolve = false;
        await CreatureCmd.TriggerAnim(Creature, "B_Skill_2", 0.5f);
        var amount = AscensionHelper.GetValueIfAscension(
            AscensionLevel.DeadlyEnemies, 2, 1);
        var ctx = new ThrowingPlayerChoiceContext();
        foreach (var ally in CombatState.Enemies.Where(e => !e.IsDead).ToList())
        {
            await PowerCmd.Apply<ThornsPower>(ctx, ally, amount, Creature, null);
            var ritual = await PowerCmd.Apply<RitualPower>(ctx, ally, amount, Creature, null);
            if (ritual != null)
            {
                typeof(RitualPower)
                    .GetField("_wasJustAppliedByEnemy", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(ritual, false);
            }
        }
    }
}
