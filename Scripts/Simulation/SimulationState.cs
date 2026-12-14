using System;
using System.Linq;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace ArknightsSimulation.Scripts.Simulation;

public static class SimulationState
{
    public static SimulationModifier? Get(IRunState? runState)
    {
        return runState?.Modifiers.OfType<SimulationModifier>().FirstOrDefault();
    }

    /// <summary>
    /// Creates and attaches the simulation modifier on demand (entering the hub).
    /// It is deliberately absent from RunState.Modifiers during normal Act 1:
    /// vanilla Neow sees any modifier and replaces its Ancient room options with
    /// modifier-only choices, which our state does not provide.
    /// </summary>
    public static SimulationModifier? Ensure(IRunState? runState)
    {
        var mod = Get(runState);
        if (mod != null)
        {
            return mod;
        }
        if (runState is not RunState concrete)
        {
            return null;
        }
        var mutable = (SimulationModifier)ModelDb.Modifier<SimulationModifier>().ToMutable();
        concrete.AddModifierDebug(mutable);
        return mutable;
    }

    public static int PlayerIndex(IRunState runState, Player player)
    {
        for (var i = 0; i < runState.Players.Count; i++)
        {
            if (ReferenceEquals(runState.Players[i], player))
            {
                return i;
            }
        }
        return -1;
    }

    public static int GetTokens(IRunState runState, Player player)
    {
        var mod = Get(runState);
        var index = PlayerIndex(runState, player);
        if (mod == null || index < 0 || index >= mod.Tokens.Length)
        {
            return 0;
        }
        return mod.Tokens[index];
    }

    public static void AddTokens(IRunState runState, Player player, int amount)
    {
        var mod = Get(runState);
        var index = PlayerIndex(runState, player);
        if (mod == null || index < 0)
        {
            return;
        }
        EnsurePlayerSize(mod, runState.Players.Count);
        mod.Tokens[index] = Math.Max(0, mod.Tokens[index] + amount);
    }

    public static void ResetForAct(SimulationModifier mod, int actIndex)
    {
        if (mod.ActIndex == actIndex)
        {
            return;
        }
        mod.ActIndex = actIndex;
        mod.NormalWins = 0;
        mod.EliteWins = 0;
        mod.BossWins = 0;
        mod.BossPool = "";
        mod.ClearFailed();
        mod.FailureDialogueMask = 0;
        mod.ShopState = "";
        for (var i = 0; i < mod.RecordedHp.Length; i++)
        {
            mod.RecordedHp[i] = -1;
        }
    }

    /// <summary>
    /// Record real HP and switch every player to full temporary HP.
    /// </summary>
    public static async Task EnterHub(IRunState runState)
    {
        var mod = Get(runState);
        if (mod == null)
        {
            return;
        }

        ResetForAct(mod, runState.CurrentActIndex);
        EnsurePlayerSize(mod, runState.Players.Count);

        for (var i = 0; i < runState.Players.Count; i++)
        {
            var player = runState.Players[i];
            if (player.Creature == null)
            {
                continue;
            }
            if (mod.RecordedHp[i] < 0)
            {
                mod.RecordedHp[i] = Math.Max(0, (int)player.Creature.CurrentHp);
                await CreatureCmd.SetCurrentHp(player.Creature, player.Creature.MaxHp);
            }
        }
    }

    /// <summary>
    /// Restore the HP recorded before entering the hub.
    /// </summary>
    public static async Task ExitHub(IRunState runState)
    {
        var mod = Get(runState);
        if (mod == null)
        {
            return;
        }

        for (var i = 0; i < runState.Players.Count && i < mod.RecordedHp.Length; i++)
        {
            var player = runState.Players[i];
            if (player.Creature == null || mod.RecordedHp[i] < 0)
            {
                continue;
            }
            var restore = Math.Min((decimal)mod.RecordedHp[i], player.Creature.MaxHp);
            await CreatureCmd.SetCurrentHp(player.Creature, restore);
            mod.RecordedHp[i] = -1;
        }
    }

    private static void EnsurePlayerSize(SimulationModifier mod, int count)
    {
        if (mod.Tokens.Length < count)
        {
            var tokens = mod.Tokens;
            Array.Resize(ref tokens, count);
            mod.Tokens = tokens;
        }
        if (mod.RecordedHp.Length < count)
        {
            var old = mod.RecordedHp;
            mod.RecordedHp = new int[count];
            Array.Fill(mod.RecordedHp, -1);
            Array.Copy(old, mod.RecordedHp, old.Length);
        }
    }
}
