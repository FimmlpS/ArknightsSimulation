using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Cresson's "non-and-existence": immune to damage until an Activate Matrix opens a window.</summary>
public sealed class NonAndExistencePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/non_and_existence_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/non_and_existence_84.png";

    public override decimal ModifyDamageCap(Creature? target, ValueProp props, Creature? dealer,
        CardModel? cardSource, CardPlay? cardPlay)
    {
        return target == Owner && !HasMatrixAttacker(dealer, cardSource) ? 0m : decimal.MaxValue;
    }

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        return target == Owner && !HasMatrixAttacker(dealer, cardSource) ? 0m : 1m;
    }

    private static bool HasMatrixAttacker(Creature? dealer, CardModel? cardSource)
    {
        if (dealer?.GetPower<MatrixPower>() != null)
        {
            return true;
        }
        return cardSource?.Owner?.Creature.GetPower<MatrixPower>() != null;
    }
}
