using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Util;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Alt Country (Empgrd after rebirth). While any unexhausted Black Snow exists, a lethal hit is
/// prevented: one Black Snow is exhausted and Empgrd heals for Amount.
/// </summary>
public sealed class AltCountryPower : CustomPowerModel
{
    private Creature? _lastDealer;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/alt_country_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/alt_country_84.png";

    public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target,
        DamageResult result, ValueProp props, Creature? dealer, CardModel? cardSource)
    {
        if (target == Owner && result.UnblockedDamage > 0 && dealer?.Player != null)
        {
            _lastDealer = dealer;
        }
        return Task.CompletedTask;
    }

    public override bool ShouldDie(Creature creature)
    {
        if (creature != Owner)
        {
            return true;
        }
        return !BlackSnowHelper.AnyExists(Owner.CombatState);
    }

    public override async Task AfterPreventingDeath(Creature creature)
    {
        if (creature != Owner)
        {
            return;
        }

        Flash();
        await CreatureCmd.SetCurrentHp(Owner, System.Math.Min(Owner.MaxHp, Owner.CurrentHp + Amount));
        await BlackSnowHelper.ExhaustOne(new ThrowingPlayerChoiceContext(), _lastDealer ?? Owner);
    }
}
