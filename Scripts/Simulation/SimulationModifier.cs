using System;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves.Runs;
using ArknightsSimulation.Scripts.Encounters.Act2;

namespace ArknightsSimulation.Scripts.Simulation;

/// <summary>
/// Run-lifetime state for the simulation domain. Injected into every new run.
/// </summary>
public sealed class SimulationModifier : CustomModifierModel
{
    public override ModifierAlignment Alignment => ModifierAlignment.None;

    /// <summary>Per-player token wallet. Index matches RunState.Players.</summary>
    [SavedProperty]
    public int[] Tokens { get; set; } = [];

    /// <summary>Real HP recorded when entering the hub; -1 means "not recorded".</summary>
    [SavedProperty]
    public int[] RecordedHp { get; set; } = [];

    [SavedProperty]
    public int NormalWins { get; set; }

    [SavedProperty]
    public int EliteWins { get; set; }

    [SavedProperty]
    public int BossWins { get; set; }

    /// <summary>Comma-separated encounter entry indices for the current act's boss pool.</summary>
    [SavedProperty]
    public string BossPool { get; set; } = "";

    [SavedProperty]
    public bool NormalFailed { get; set; }

    [SavedProperty]
    public bool EliteFailed { get; set; }

    [SavedProperty]
    public bool BossFailed { get; set; }

    [SavedProperty]
    public int FailedActIndex { get; set; } = -1;

    public bool Failed
    {
        get => NormalFailed || EliteFailed || BossFailed;
        set
        {
            if (value)
            {
                BossFailed = true;
                if (FailedActIndex < 0)
                {
                    FailedActIndex = ActIndex;
                }
            }
        }
    }

    public bool AnyFailed(int actIndex) =>
        FailedActIndex == actIndex && (NormalFailed || EliteFailed || BossFailed);

    public bool IsFailed(RoomType roomType, int actIndex)
    {
        if (FailedActIndex != actIndex)
        {
            return false;
        }
        return roomType switch
        {
            RoomType.Monster => NormalFailed,
            RoomType.Elite => EliteFailed,
            RoomType.Boss => BossFailed,
            _ => false
        };
    }

    [SavedProperty]
    public int FailureDialogueMask { get; set; }

    public bool HasFailureDialogueShown(Player player)
    {
        var index = PlayerIndex(player);
        return index >= 0 && (FailureDialogueMask & (1 << index)) != 0;
    }

    public void MarkFailureDialogueShown(Player player)
    {
        var index = PlayerIndex(player);
        if (index >= 0)
        {
            FailureDialogueMask |= 1 << index;
        }
    }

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
        return -1;
    }

    public bool IsFailed(RoomType roomType) => roomType switch
    {
        RoomType.Monster => NormalFailed,
        RoomType.Elite => EliteFailed,
        RoomType.Boss => BossFailed,
        _ => false
    };

    public void MarkFailed(RoomType roomType, int actIndex)
    {
        if (FailedActIndex != actIndex)
        {
            NormalFailed = false;
            EliteFailed = false;
            BossFailed = false;
            FailedActIndex = actIndex;
        }
        switch (roomType)
        {
            case RoomType.Monster:
                NormalFailed = true;
                break;
            case RoomType.Elite:
                EliteFailed = true;
                break;
            case RoomType.Boss:
                BossFailed = true;
                break;
        }
    }

    public void ClearFailed()
    {
        NormalFailed = false;
        EliteFailed = false;
        BossFailed = false;
        FailedActIndex = -1;
    }

    /// <summary>Act index this state belongs to; used to reset per-act state.</summary>
    [SavedProperty]
    public int ActIndex { get; set; } = -1;

    /// <summary>Serialized shop state (see SimulationShop).</summary>
    [SavedProperty]
    public string ShopState { get; set; } = "";

    /// <summary>
    /// Encounter id of a simulation battle saved at combat start. On load the hub re-enters this
    /// battle immediately, so SL cannot reroll the hub/shop after committing to a fight.
    /// </summary>
    [SavedProperty]
    public string PendingBattle { get; set; } = "";

    /// <summary>
    /// Award tokens before the game's automatic combat-end save, so reloading keeps them.
    /// </summary>
    public override Task AfterCombatVictory(CombatRoom room)
    {
        if (room.Encounter is not ISimulationEncounter)
        {
            return Task.CompletedTask;
        }

        var runState = room.CombatState.RunState;
        var reward = (int)Math.Round(70m * (1m + 0.15m * BossWins));
        foreach (var player in room.CombatState.Players)
        {
            SimulationState.AddTokens(runState, player, reward);
        }
        BossWins++;
        foreach (var player in room.CombatState.Players)
        {
            SimulationShop.Restock(this, player);
        }
        return Task.CompletedTask;
    }
}
