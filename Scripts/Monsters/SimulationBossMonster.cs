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

    public override int MinInitialHp => SimulationScaling.Scale(
        AscensionHelper.GetValueIfAscension(AscensionLevel.ToughEnemies, AscensionHp, BaseHp),
        RoomType.Boss);

    public override int MaxInitialHp => MinInitialHp;

    public override string? CustomVisualPath => VisualScene;

    public override NCreatureVisuals? CreateCustomVisuals()
        => NodeFactory<NCreatureVisuals>.CreateFromScene(VisualScene);

    public override CreatureAnimator? SetupCustomAnimationStates(MegaSprite controller)
        => SetupAnimationState(controller, "Idle", "Die", false, null, false, AttackAnimation);

    protected int Scaled(int baseValue) => SimulationScaling.Scale(baseValue, RoomType.Boss);
}
