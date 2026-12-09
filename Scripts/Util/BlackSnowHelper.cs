using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using ArknightsSimulation.Scripts.Cards.Status;

namespace ArknightsSimulation.Scripts.Util;

/// <summary>
/// Black Snow helpers shared by Empgrd's powers, cards and damage hooks.
/// Every player owns their own Black Snows, so all bookkeeping is per-player.
/// </summary>
public static class BlackSnowHelper
{
    public static int Count(Creature? creature)
    {
        var player = creature?.Player;
        return player == null ? 0 : Count(player);
    }

    public static int Count(Player player)
    {
        if (player.PlayerCombatState == null)
        {
            return 0;
        }

        return CardPile.GetCards(player, PileType.Draw, PileType.Hand, PileType.Discard)
            .Count(card => card is BlackSnowCard);
    }

    public static IEnumerable<BlackSnowCard> Cards(Player player)
    {
        if (player.PlayerCombatState == null)
        {
            yield break;
        }

        foreach (var card in CardPile.GetCards(player, PileType.Draw, PileType.Hand, PileType.Discard))
        {
            if (card is BlackSnowCard blackSnow)
            {
                yield return blackSnow;
            }
        }
    }

    /// <summary>Creates Black Snow for a player and puts it into the requested combat pile.</summary>
    public static async Task Add(Player player, PileType pileType, int count, bool upgraded)
    {
        var combatState = player.Creature.CombatState;
        if (combatState == null || count <= 0 || player.Creature.IsDead)
        {
            return;
        }

        var results = new List<CardPileAddResult>();
        for (var i = 0; i < count; i++)
        {
            var card = combatState.CreateCard<BlackSnowCard>(player);
            if (upgraded && !card.IsUpgraded)
            {
                card.UpgradeInternal();
                card.FinalizeUpgradeInternal();
            }

            results.Add(await CardPileCmd.AddGeneratedCardToCombat(
                card, pileType, null,
                pileType == PileType.Draw ? CardPilePosition.Random : CardPilePosition.Bottom));
        }

        // Mirror the card-insertion animation used by Aeonglass: show the generated cards
        // flying into the discard pile for the local player.
        if (pileType == PileType.Discard && results.Count > 0 && LocalContext.IsMe(player))
        {
            var style = results.Count <= 5
                ? CardPreviewStyle.HorizontalLayout
                : CardPreviewStyle.MessyLayout;
            CardCmd.PreviewCardPileAdd(results, 1.2f, style);
            await Cmd.Wait(1f);
        }
    }

    public static async Task AddForAllPlayers(ICombatState combatState, PileType pileType,
        int count, bool upgraded)
    {
        foreach (var player in combatState.Players)
        {
            await Add(player, pileType, count, upgraded);
        }
    }

    /// <summary>Exhausts one Black Snow from the player that owns the most of them.</summary>
    public static async Task<bool> ExhaustOne(PlayerChoiceContext choiceContext, Creature? preferred)
    {
        var combatState = preferred?.CombatState ?? preferred?.Player?.Creature.CombatState;
        if (combatState == null)
        {
            return false;
        }

        var ordered = new List<Player>();
        if (preferred?.Player != null)
        {
            ordered.Add(preferred.Player);
        }
        ordered.AddRange(combatState.Players.Where(p => p != preferred?.Player));
        foreach (var player in ordered)
        {
            var card = Cards(player).FirstOrDefault();
            if (card == null)
            {
                continue;
            }

            await CardCmd.Exhaust(choiceContext, card, false, true);
            return true;
        }

        return false;
    }

    public static bool AnyExists(ICombatState? combatState)
        => combatState != null && combatState.Players.Any(p => Count(p) > 0);
}
