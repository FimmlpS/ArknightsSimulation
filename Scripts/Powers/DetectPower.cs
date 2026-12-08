using System;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Dsbish redirects 80% of damage dealt to its allies onto itself.</summary>
public sealed class DetectPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/detect_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/detect_84.png";

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (target == null || target == Owner || Owner.IsDead || target.Side != Owner.Side)
        {
            return 1m;
        }
        return 0.2m;
    }

    public override async Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target == Owner || Owner.IsDead || target.Side != Owner.Side || result.UnblockedDamage <= 0)
        {
            return;
        }

        var transfer = (int)Math.Floor(result.UnblockedDamage * 0.8m);
        if (transfer > 0)
        {
            await CreatureCmd.SetCurrentHp(Owner, Math.Max(1, Owner.CurrentHp - transfer));
        }
    }
}
