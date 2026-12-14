using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ArknightsSimulation.Scripts.Cards.Skill;
using ArknightsSimulation.Scripts.Monsters.Act2;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>After playing Activate Matrix, the next N cards can damage Cresson.</summary>
public sealed class MatrixPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/matrix_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/matrix_84.png";

    public override Task AfterApplied(Creature? applier, CardModel? cardSource)
    {
        Act2BossVfx.RefreshCressonInvincibility(Owner.CombatState);
        return Task.CompletedTask;
    }

    public override Task AfterRemoved(Creature oldOwner)
    {
        Act2BossVfx.RefreshCressonInvincibility(oldOwner.CombatState);
        return Task.CompletedTask;
    }

    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Card is ActivateMatrixCard ||
            Owner.Player == null ||
            cardPlay.Card.Owner != Owner.Player)
        {
            return;
        }

        SetAmount(Amount - 1);
        if (Amount <= 0)
        {
            await PowerCmd.Remove(this);
        }
    }
}
