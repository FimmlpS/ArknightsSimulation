using System;
using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace ArknightsSimulation.Scripts.Simulation;

public static class SimulationShop
{
    public const int RelicSlots = 3;
    public const int CardSlots = 4;
    public const int HealCost = 25;
    public const int RefreshCost = 20;

    private const int HealIndex = RelicSlots;
    private const int CardIndex = RelicSlots + 1;
    private const int StateLength = CardIndex + CardSlots;
    private const char PlayerSeparator = '\u001e';

    private static int PlayerIndex(Player player)
    {
        var players = player.RunState.Players;
        for (var i = 0; i < players.Count; i++)
        {
            if (ReferenceEquals(players[i], player))
            {
                return i;
            }
        }
        return 0;
    }

    private static string GetState(SimulationModifier mod, Player player)
    {
        var states = (mod.ShopState ?? "").Split(PlayerSeparator);
        var index = PlayerIndex(player);
        return index < states.Length ? states[index] : "";
    }

    private static void SetState(SimulationModifier mod, Player player, string state)
    {
        var index = PlayerIndex(player);
        var states = (mod.ShopState ?? "").Split(PlayerSeparator).ToList();
        while (states.Count <= index)
        {
            states.Add("");
        }
        states[index] = state;
        mod.ShopState = string.Join(PlayerSeparator, states);
    }

    public static int PriceFor(RelicRarity rarity) => rarity switch
    {
        RelicRarity.Common => 50,
        RelicRarity.Uncommon => 75,
        RelicRarity.Rare => 125,
        _ => 100
    };

    public static int CardPriceFor(CardRarity rarity) => rarity switch
    {
        CardRarity.Common => 20,
        CardRarity.Uncommon => 45,
        CardRarity.Rare => 80,
        _ => 30
    };

    public static string[] Parse(string state)
    {
        var parts = (state ?? "").Split('|');
        if (parts.Length < StateLength)
        {
            Array.Resize(ref parts, StateLength);
        }
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] ??= "";
        }
        return parts;
    }

    public static string Join(IReadOnlyList<string> parts) => string.Join('|', parts);

    public static void EnsureOffers(SimulationModifier mod, Player player)
    {
        var state = GetState(mod, player);
        var parts = Parse(state);
        var changed = false;
        for (var i = 0; i < RelicSlots; i++)
        {
            if (!string.IsNullOrEmpty(parts[i]))
            {
                continue;
            }
            parts[i] = PullRelicEntry(player) ?? "";
            changed = changed || !string.IsNullOrEmpty(parts[i]);
        }
        for (var i = 0; i < CardSlots; i++)
        {
            if (!string.IsNullOrEmpty(parts[CardIndex + i]))
            {
                continue;
            }
            parts[CardIndex + i] = PullCardEntry(player) ?? "";
            changed = changed || !string.IsNullOrEmpty(parts[CardIndex + i]);
        }
        if (changed || string.IsNullOrEmpty(state))
        {
            SetState(mod, player, Join(parts));
        }
    }

    public static void Restock(SimulationModifier mod, Player player)
    {
        var parts = Parse(GetState(mod, player));
        for (var i = 0; i < RelicSlots; i++)
        {
            if (string.IsNullOrEmpty(parts[i]))
            {
                parts[i] = PullRelicEntry(player) ?? "";
            }
        }
        for (var i = 0; i < CardSlots; i++)
        {
            if (string.IsNullOrEmpty(parts[CardIndex + i]))
            {
                parts[CardIndex + i] = PullCardEntry(player) ?? "";
            }
        }
        parts[HealIndex] = "0";
        SetState(mod, player, Join(parts));
    }

    public static bool Refresh(SimulationModifier mod, Player player)
    {
        var parts = Parse(GetState(mod, player));
        for (var i = 0; i < RelicSlots; i++)
        {
            parts[i] = PullRelicEntry(player) ?? "";
        }
        for (var i = 0; i < CardSlots; i++)
        {
            parts[CardIndex + i] = PullCardEntry(player) ?? "";
        }
        SetState(mod, player, Join(parts));
        return true;
    }

    public static RelicModel? Resolve(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
        {
            return null;
        }
        return ModelDb.AllRelics.FirstOrDefault(r => r.Id.Entry == entry);
    }

    public static CardModel? ResolveCard(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
        {
            return null;
        }
        return ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == entry);
    }

    public static bool HealSold(SimulationModifier mod, Player player)
    {
        var parts = Parse(GetState(mod, player));
        return parts[HealIndex] == "1";
    }

    public static void MarkHealSold(SimulationModifier mod, Player player)
    {
        var parts = Parse(GetState(mod, player));
        parts[HealIndex] = "1";
        SetState(mod, player, Join(parts));
    }

    public static void MarkRelicSold(SimulationModifier mod, Player player, int slot)
    {
        var parts = Parse(GetState(mod, player));
        if (slot >= 0 && slot < RelicSlots)
        {
            parts[slot] = "";
            SetState(mod, player, Join(parts));
        }
    }

    public static void MarkCardSold(SimulationModifier mod, Player player, int slot)
    {
        var parts = Parse(GetState(mod, player));
        if (slot >= 0 && slot < CardSlots)
        {
            parts[CardIndex + slot] = "";
            SetState(mod, player, Join(parts));
        }
    }

    public static string CardEntry(SimulationModifier mod, Player player, int slot)
    {
        var parts = Parse(GetState(mod, player));
        return slot >= 0 && slot < CardSlots ? parts[CardIndex + slot] : "";
    }

    private static string? PullRelicEntry(Player player)
    {
        try
        {
            var relic = RelicFactory.PullNextRelicFromBack(
                player,
                RelicFactory.RollRarity(player.PlayerRng.Shops),
                r => r.IsAllowedInShops && player.Relics.All(owned => owned.Id != r.Id));
            return relic.Id.Entry;
        }
        catch (Exception e)
        {
            MegaCrit.Sts2.Core.Logging.Log.Warn($"[ArknightsSimulation] relic roll failed: {e.Message}");
            return null;
        }
    }

    private static string? PullCardEntry(Player player)
    {
        try
        {
            var pool = player.Character.CardPool
                .GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
                .Where(c => c.Rarity is CardRarity.Common or CardRarity.Uncommon or CardRarity.Rare)
                .Where(c => c.Type is CardType.Attack or CardType.Skill or CardType.Power)
                .Where(c => c.IsAllowedInRun(player.RunState))
                .ToList();
            if (pool.Count == 0)
            {
                return null;
            }

            var roll = player.PlayerRng.Shops.NextInt(100);
            var rarity = roll < 60 ? CardRarity.Common
                : roll < 90 ? CardRarity.Uncommon
                : CardRarity.Rare;
            var candidates = pool.Where(c => c.Rarity == rarity).ToList();
            if (candidates.Count == 0)
            {
                candidates = pool;
            }
            return player.PlayerRng.Shops.NextItem(candidates)?.Id.Entry;
        }
        catch (Exception e)
        {
            MegaCrit.Sts2.Core.Logging.Log.Warn($"[ArknightsSimulation] card roll failed: {e.Message}");
            return null;
        }
    }
}
