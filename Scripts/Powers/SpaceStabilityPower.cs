using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using ArknightsSimulation.Scripts.Cards.Skill;

namespace ArknightsSimulation.Scripts.Powers;

/// <summary>Each player turn, add one Activate Matrix to hand.</summary>
public sealed class SpaceStabilityPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string? CustomPackedIconPath => "res://ArknightsSimulation/images/powers/space_stability_32.png";
    public override string? CustomBigIconPath => "res://ArknightsSimulation/images/powers/space_stability_84.png";

    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext,
        MegaCrit.Sts2.Core.Entities.Players.Player player)
    {
        if (player != Owner.Player)
        {
            return;
        }
        await CardPileCmd.AddToCombatAndPreview<ActivateMatrixCard>(
            Owner, PileType.Hand, 1, null);
    }
}
