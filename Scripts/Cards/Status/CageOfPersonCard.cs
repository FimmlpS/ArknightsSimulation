using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace ArknightsSimulation.Scripts.Cards.Status;

/// <summary>
/// Cage of Person. While it is in hand, the adjacent cards (one on each side, two when upgraded)
/// cannot be played.
/// </summary>
[Pool(typeof(TokenCardPool))]
public sealed class CageOfPersonCard : CustomCardModel
{
    public override string? CustomPortraitPath => "res://ArknightsSimulation/images/cards/cage_of_person.png";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new[] { new DynamicVar("Adjacent", 1m) };

    public CageOfPersonCard() : base(1, CardType.Status, CardRarity.Token, TargetType.None)
    {
    }

    protected override void OnUpgrade() => DynamicVars["Adjacent"].UpgradeValueBy(1);

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        => Task.CompletedTask;

    public override bool ShouldPlay(CardModel card, AutoPlayType autoPlayType)
    {
        if (card.Owner != Owner || card is CageOfPersonCard || autoPlayType != AutoPlayType.None)
        {
            return true;
        }

        var pile = Pile;
        if (pile == null || pile.Type != PileType.Hand)
        {
            return true;
        }

        var hand = PileType.Hand.GetPile(Owner).Cards;
        var selfIndex = IndexOf(hand, this);
        var cardIndex = IndexOf(hand, card);
        if (selfIndex < 0 || cardIndex < 0)
        {
            return true;
        }

        var range = (int)DynamicVars["Adjacent"].BaseValue;
        return Math.Abs(selfIndex - cardIndex) > range;
    }

    private static int IndexOf(IReadOnlyList<CardModel> cards, CardModel card)
    {
        for (var i = 0; i < cards.Count; i++)
        {
            if (cards[i] == card)
            {
                return i;
            }
        }
        return -1;
    }
}
