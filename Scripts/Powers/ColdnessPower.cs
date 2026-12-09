using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Will of Sami's coldness: reduces incoming damage by Amount. Each card played halves it;
/// at zero it resets, constricts the player and gives the owner strength.
/// </summary>
public sealed class ColdnessPower : CustomPowerModel
{
    private int _maxLevel = 16;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/coldness_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/coldness_84.png";

    public override async Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        _maxLevel = Math.Max(1, Amount);
        await base.AfterApplied(applier, cardSource);
    }

    public override decimal ModifyDamageAdditive(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target != Owner)
        {
            return 0m;
        }

        // Additive hooks return a delta, so reduce by up to the remaining damage.
        return -Math.Min(Amount, amount);
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card.Owner?.Creature == Owner || Owner.IsDead)
        {
            return;
        }

        var next = Math.Max(0, Amount - (Amount + 1) / 2);
        SetAmount(next);
        if (next > 0)
        {
            return;
        }

        SetAmount(_maxLevel);
        await PowerCmd.Apply<ConstrictPower>(choiceContext, Owner, 2m, Owner, null);
        await PowerCmd.Apply<StrengthPower>(choiceContext, Owner, 1m, Owner, null);
    }
}
