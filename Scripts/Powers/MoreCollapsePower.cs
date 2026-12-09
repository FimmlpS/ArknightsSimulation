using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using ArknightsSimulation.Scripts.Monsters.Act3;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Empgrd's collapse. While present it keeps the half-dead corpse in combat, prevents combat
/// from ending and makes it untargetable. It is removed when the rebirth move resolves.
/// </summary>
public sealed class MoreCollapsePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";

    public override bool ShouldAllowHitting(Creature creature)
    {
        if (creature != Owner)
        {
            return true;
        }
        return Owner.Monster is not Empgrd { HalfDead: true };
    }

    public override bool ShouldStopCombatFromEnding() => true;

    public override bool ShouldCreatureBeRemovedFromCombatAfterDeath(Creature creature)
        => creature != Owner;

    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => false;
}
