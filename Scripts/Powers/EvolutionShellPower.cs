using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Dsbish's hardened shell. Absorbs up to Amount damage over the whole combat. Unlike the base
/// game's per-turn shell this value only refills when the power is applied again.
/// </summary>
public sealed class EvolutionShellPower : CustomPowerModel
{
    public override bool ShouldScaleInMultiplayer => true;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/simulation_anchor_84.png";

    private class Data
    {
        public decimal damageReceivedThisTurn;
    }

    public override PowerType Type => PowerType.Buff;

    public override PowerStackType StackType => PowerStackType.Counter;

    public override int DisplayAmount => (int)Math.Max(0m, (decimal)Amount - GetInternalData<Data>().damageReceivedThisTurn);

    protected override object InitInternalData()
    {
        return new Data();
    }

    public override decimal ModifyHpLostBeforeOstyLate(Creature target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        if (target != Owner)
        {
            return amount;
        }

        if (amount == 0m)
        {
            return amount;
        }

        return Math.Min(amount, (decimal)Amount - GetInternalData<Data>().damageReceivedThisTurn);
    }

    public override Task AfterModifyingHpLostBeforeOsty()
    {
        Flash();
        return Task.CompletedTask;
    }

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target != Owner)
        {
            return Task.CompletedTask;
        }

        if (result.WasFullyBlocked)
        {
            return Task.CompletedTask;
        }

        Data internalData = GetInternalData<Data>();
        internalData.damageReceivedThisTurn += (decimal)result.UnblockedDamage;
        InvokeDisplayAmountChanged();
        if (internalData.damageReceivedThisTurn >= (decimal)Amount)
        {
            Owner.HpDisplay = HpDisplay.InfiniteWithNumbers;
        }

        return Task.CompletedTask;
    }

    //
    // Summary:
    //     The received-damage counter resets at the start of every side turn, not once
    //     per round, so the owner caps damage at its full amount again on the enemy turn
    //     as well as on the player turn. There is no filter on side for that reason. Closed
    //     as designed in PRG-4482 and PRG-6913.
    public override Task BeforeSideTurnStart(PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        GetInternalData<Data>().damageReceivedThisTurn = 0m;
        InvokeDisplayAmountChanged();
        Owner.HpDisplay = HpDisplay.Normal;
        return Task.CompletedTask;
    }
}
