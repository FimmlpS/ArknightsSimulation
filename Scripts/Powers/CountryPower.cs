using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Util;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Empgrd's Country. At the end of the enemy turn every player gains Black Snow in their discard
/// pile. Each unexhausted Black Snow adds damage to that player's attacks, and Empgrd ignores the
/// same amount when that player attacks it (the two cancel out against Empgrd itself).
/// </summary>
public sealed class CountryPower : CustomPowerModel
{
    private const int TurnsBetweenBlackSnow = 3;
    private const int BlackSnowPerTrigger = 2;

    private int _turnsUntilBlackSnow = TurnsBetweenBlackSnow;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/country_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/country_84.png";

    /// <summary>Show the remaining turns in the three-turn countdown.</summary>
    public override int DisplayAmount => _turnsUntilBlackSnow;

    // Empgrd keeps Country while half-dead so it can keep adding Black Snow.
    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => false;

    /// <summary>The rebirth turn counts as turn 1 of a fresh three-turn cycle.</summary>
    public void ResetCountdown()
    {
        _turnsUntilBlackSnow = TurnsBetweenBlackSnow;
        InvokeDisplayAmountChanged();
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        IEnumerable<Creature> participants)
    {
        // Keep adding Black Snow even while Empgrd is half-dead (0 HP, kept in combat by
        // MoreCollapsePower). It must not be skipped just because IsDead is true.
        if (side != CombatSide.Enemy || Owner.CombatState == null
            || !participants.Contains(Owner))
        {
            return;
        }

        _turnsUntilBlackSnow--;
        if (_turnsUntilBlackSnow > 0)
        {
            InvokeDisplayAmountChanged();
            return;
        }

        _turnsUntilBlackSnow = TurnsBetweenBlackSnow;
        InvokeDisplayAmountChanged();
        var upgraded = Owner.GetPower<AltCountryPower>() != null;
        await BlackSnowHelper.AddForAllPlayers(
            Owner.CombatState, PileType.Discard, BlackSnowPerTrigger, upgraded);
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (Owner.IsDead || target == null || dealer?.Player == null
            || dealer.Side != CombatSide.Player || target.Side != CombatSide.Enemy
            || !props.IsPoweredAttack())
        {
            // ModifyDamageAdditive returns a delta; 0 means "no change".
            return 0m;
        }

        var blackSnows = BlackSnowHelper.Count(dealer);
        if (blackSnows <= 0)
        {
            return 0m;
        }

        // Every Black Snow increases that player's attack damage. Against Empgrd itself the
        // matching reduction cancels it out, so the preview stays at the true value.
        return target == Owner ? 0m : blackSnows;
    }

    public override decimal ModifyHpLostBeforeOsty(Creature target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, DamagePreviewTiming timing)
    {
        // The "reduce HP loss" half also applies to non-attack HP loss (poison, etc.), but never
        // to the player's own HP loss.
        if (Owner.IsDead || target != Owner)
        {
            return amount;
        }

        return System.Math.Max(0m, amount - BlackSnowHelper.Count(dealer));
    }
}
