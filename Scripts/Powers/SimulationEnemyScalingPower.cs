using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Simulation-domain scaling applied to every enemy in a simulation combat, including enemies from
/// other mods. Max HP uses the ascension reverse-scaling; attack damage additionally uses the
/// per-win enhancement. Player self-damage and non-attack damage are never touched.
/// </summary>
public sealed class SimulationEnemyScalingPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath =>
        "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath =>
        "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";

    // Half-dead bosses keep their scaling until the rebirth move resolves.
    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => false;

    private static decimal HpMultiplier => SimulationAscension.Factor;

    private decimal AttackMultiplier
    {
        get
        {
            var roomType = Owner.CombatState?.Encounter?.RoomType ?? RoomType.Monster;
            return SimulationScaling.Multiplier(roomType) * SimulationAscension.Factor;
        }
    }

    public override LocString Description
    {
        get
        {
            var loc = new LocString("powers", base.Id.Entry + ".description");
            loc.Add("AttackPercent", (int)Math.Round((AttackMultiplier - 1m) * 100m));
            loc.Add("HpPercent", (int)Math.Round((HpMultiplier - 1m) * 100m));
            return loc;
        }
    }

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        var factor = HpMultiplier;
        if (factor == 1m || Owner.IsDead || Owner.MaxHp <= 0)
        {
            return;
        }

        var oldMax = Owner.MaxHp;
        var oldCurrent = Owner.CurrentHp;
        var newMax = Math.Max(1, (int)Math.Floor(oldMax * factor));
        var newCurrent = Math.Max(1, (int)Math.Floor(oldCurrent * factor));
        await CreatureCmd.SetMaxHp(Owner, newMax);
        await CreatureCmd.SetCurrentHp(Owner, Math.Min(newMax, newCurrent));
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || target?.Side != CombatSide.Player || !props.IsPoweredAttack())
        {
            return 1m;
        }
        return AttackMultiplier;
    }
}
