using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using ArknightsSimulation.Scripts.Monsters.Act3;

namespace ArknightsSimulation.Scripts.Cards.Status;

[Pool(typeof(TokenCardPool))]
public sealed class BlackSnowCard : CustomCardModel
{
    public override string? CustomPortraitPath => "res://ArknightsSimulation/images/cards/black_snow.png";

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    public BlackSnowCard() : base(0, CardType.Status, CardRarity.Token, TargetType.None)
    {
    }

    protected override Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
        => Task.CompletedTask;

    public override async Task AfterCardExhausted(PlayerChoiceContext choiceContext, CardModel card,
        bool causedByEthereal)
    {
        if (card != this || CombatState == null)
        {
            return;
        }

        var empgrd = CombatState.Enemies.FirstOrDefault(e => e.Monster is Empgrd);
        if (empgrd?.Monster is Empgrd model && !empgrd.IsDead)
        {
            await model.Creature.TakeTurn();
            model.RollMove(CombatState.PlayerCreatures);
        }
    }
}
