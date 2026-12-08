using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using ArknightsSimulation.Scripts.Monsters.Act3;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Whenever the player gains block, Smephi gets temporary strength for its next attack.</summary>
public sealed class ToxicPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/toxic_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/toxic_84.png";

    public override async Task AfterBlockGained(Creature creature, decimal amount, ValueProp props,
        CardModel? cardSource)
    {
        if (creature != Owner || Owner.CombatState == null)
        {
            return;
        }

        var smephi = Owner.CombatState.Enemies.FirstOrDefault(e => e.Monster is Smephi && !e.IsDead);
        if (smephi != null)
        {
            await PowerCmd.Apply<TemporaryStrengthPower>(
                new ThrowingPlayerChoiceContext(), smephi, 1m, Owner, null);
        }
    }

    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side,
        System.Collections.Generic.IEnumerable<Creature> participants)
    {
        if (side == CombatSide.Player)
        {
            await PowerCmd.Decrement(this);
        }
    }
}
