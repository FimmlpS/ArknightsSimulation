using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using ArknightsSimulation.Scripts.Powers;

namespace ArknightsSimulation.Scripts.Cards.Skill;

[Pool(typeof(TokenCardPool))]
public sealed class ActivateMatrixCard : CustomCardModel
{
    public override string? CustomPortraitPath => "res://ArknightsSimulation/images/cards/activate_matrix.png";

    public override IEnumerable<CardKeyword> CanonicalKeywords => new[] { CardKeyword.Exhaust };

    protected override IEnumerable<DynamicVar> CanonicalVars =>
        new[] { new DynamicVar("Matrix", 2m) };

    public ActivateMatrixCard() : base(0, CardType.Skill, CardRarity.Token, TargetType.None)
    {
    }

    protected override void OnUpgrade() => DynamicVars["Matrix"].UpgradeValueBy(3);

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (CombatState == null)
        {
            return;
        }

        await PowerCmd.Apply<MatrixPower>(
            choiceContext, Owner!.Creature, IsUpgraded ? 5m : 2m, Owner.Creature, this);
    }
}
