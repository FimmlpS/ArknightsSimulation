using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>
/// Fear. The next card the affected player draws costs Amount more for the rest of combat,
/// then this power is removed.
/// </summary>
public sealed class ScarePower : CustomPowerModel
{
    public override PowerType Type => PowerType.Debuff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/scare_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/scare_84.png";

    public override async Task AfterCardDrawn(PlayerChoiceContext choiceContext, CardModel card,
        bool fromHandDraw)
    {
        if (Owner.Player == null || card.Owner != Owner.Player || card.EnergyCost.CostsX
            || card.EnergyCost.Canonical < 0)
        {
            return;
        }

        Flash();
        card.EnergyCost.AddThisCombat((int)Amount);
        await PowerCmd.Remove(this);
    }
}
