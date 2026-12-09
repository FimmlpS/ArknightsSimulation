using BaseLib.Abstracts;
using BaseLib.Utils.NodeFactories;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Ascension;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Monsters;

public abstract class SimulationBossMonster : CustomMonsterModel
{
    protected abstract int BaseHp { get; }
    protected abstract int AscensionHp { get; }
    protected abstract string VisualScene { get; }
    protected virtual string AttackAnimation => "Attack";

    public override bool HasDeathSfx => false;

    public override int MinInitialHp =>
        AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionHp, BaseHp);

    public override int MaxInitialHp => MinInitialHp;

    public override string? CustomVisualPath => VisualScene;

    public override NCreatureVisuals? CreateCustomVisuals()
        => NodeFactory<NCreatureVisuals>.CreateFromScene(VisualScene);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => BuildAnimator(controller, "Idle", "Die", AttackAnimation);

    internal static CreatureAnimator BuildAnimator(MegaSprite controller, string idleName,
        string deadName, params string[] attackAnimations)
    {
        var idle = new AnimState(idleName, true);
        var dead = new AnimState(deadName);
        var animator = new CreatureAnimator(idle, controller);
        animator.AddAnyState("Idle", idle);
        animator.AddAnyState("Dead", dead);
        foreach (var animation in attackAnimations)
        {
            if (string.IsNullOrEmpty(animation) || animation == idleName)
            {
                continue;
            }
            var attack = new AnimState(animation) { NextState = idle };
            animator.AddAnyState(animation, attack);
        }
        return animator;
    }

    protected int ScaledStat(int baseValue) =>
        SimulationScaling.ScaleStat(baseValue, RoomType.Boss);
}
