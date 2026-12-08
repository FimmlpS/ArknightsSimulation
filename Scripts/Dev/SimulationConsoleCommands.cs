using System;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Dev;

public sealed class SimStatusCmd : AbstractConsoleCmd
{
    public override string CmdName => "simstatus";
    public override string Args => "";
    public override string Description => "Print simulation-domain state.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => new(true, SimulationTestDriver.Describe());
}

public sealed class SimEnterCmd : AbstractConsoleCmd
{
    public override string CmdName => "simenter";
    public override string Args => "";
    public override string Description => "Enter the simulation hub.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => new(SimulationTestDriver.EnterHubAsync(), true, "entering simulation hub");
}

public sealed class SimLeaveCmd : AbstractConsoleCmd
{
    public override string CmdName => "simleave";
    public override string Args => "";
    public override string Description => "Leave the simulation hub.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => new(SimulationTestDriver.LeaveHubAsync(), true, "leaving simulation hub");
}

public sealed class SimClickCmd : AbstractConsoleCmd
{
    public override string CmdName => "simclick";
    public override string Args => "";
    public override string Description => "Click the boss-reward 'enter simulation' button if present.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => SimulationTestDriver.ClickRewardsEntry()
            ? new CmdResult(true, "clicked enter-simulation button")
            : new CmdResult(false, "no enter-simulation button on top overlay");
}

public sealed class SimBossCmd : AbstractConsoleCmd
{
    public override string CmdName => "simboss";
    public override string Args => "";
    public override string Description => "Start the next boss battle from the simulation hub.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => SimulationTestDriver.EnterBossBattle()
            ? new CmdResult(true, "boss battle started")
            : new CmdResult(false, "not in the simulation hub");
}

public sealed class SimHoverCmd : AbstractConsoleCmd
{
    public override string CmdName => "simhover";
    public override string Args => "<closure|normal|elite|boss>";
    public override string Description => "Test helper: show the hub hover outline/tooltip.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 1)
        {
            return new CmdResult(false, "usage: simhover <closure|normal|elite|boss>");
        }
        return SimulationTestDriver.DebugHover(args[0])
            ? new CmdResult(true, $"hover {args[0]}")
            : new CmdResult(false, "hub node not found");
    }
}

public sealed class SimShopCmd : AbstractConsoleCmd
{
    public override string CmdName => "simshop";
    public override string Args => "";
    public override string Description => "Test helper: open the shop overlay.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => SimulationTestDriver.DebugOpenShop()
            ? new CmdResult(true, "shop opened")
            : new CmdResult(false, "hub node not found");
}

public sealed class SimBuyCmd : AbstractConsoleCmd
{
    public override string CmdName => "simbuy";
    public override string Args => "<0|1|2|heal>";
    public override string Description => "Test helper: buy a shop relic slot or the heal.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 1)
        {
            return new CmdResult(false, "usage: simbuy <0|1|2|heal>");
        }
        return new CmdResult(true, SimulationTestDriver.DebugBuy(args[0]));
    }
}

public sealed class SimRefreshShopCmd : AbstractConsoleCmd
{
    public override string CmdName => "simrefresh";
    public override string Args => "";
    public override string Description => "Test helper: refresh the shop.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
        => new(true, SimulationTestDriver.DebugRefreshShop());
}

public sealed class SimPlayCmd : AbstractConsoleCmd
{
    public override string CmdName => "simplay";
    public override string Args => "<hand-index|card-id>";
    public override string Description => "Test helper: auto-play a card from the local player's hand.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 1)
        {
            return new CmdResult(false, "usage: simplay <hand-index|card-id>");
        }
        return new CmdResult(SimulationTestDriver.PlayFromHandAsync(args[0]), true, "play queued");
    }
}

public sealed class SimTokensCmd : AbstractConsoleCmd
{
    public override string CmdName => "simtokens";
    public override string Args => "<amount:int>";
    public override string Description => "Add or remove simulation tokens for the local player.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 1 || !int.TryParse(args[0], out var amount))
        {
            return new CmdResult(false, "usage: simtokens <amount>");
        }
        return new CmdResult(true, SimulationTestDriver.AddTokens(amount));
    }
}

public sealed class SimMouseCmd : AbstractConsoleCmd
{
    public override string CmdName => "simmouse";
    public override string Args => "<x:float> <y:float>";
    public override string Description => "Move the mouse to a design-space (1920x1080) position.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 2 || !float.TryParse(args[0], out var x) || !float.TryParse(args[1], out var y))
        {
            return new CmdResult(false, "usage: simmouse <x> <y>");
        }
        return new CmdResult(true, SimulationTestDriver.MoveMouse(x, y));
    }
}

public sealed class SimClickXyCmd : AbstractConsoleCmd
{
    public override string CmdName => "simclickxy";
    public override string Args => "<x:float> <y:float>";
    public override string Description => "Click a design-space (1920x1080) position.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 2 || !float.TryParse(args[0], out var x) || !float.TryParse(args[1], out var y))
        {
            return new CmdResult(false, "usage: simclickxy <x> <y>");
        }
        return new CmdResult(true, SimulationTestDriver.ClickMouse(x, y));
    }
}

public sealed class SimFailCmd : AbstractConsoleCmd
{
    public override string CmdName => "simfail";
    public override string Args => "[true|false]";
    public override string Description => "Set/clear the simulation failed flag.";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        var failed = args.Length == 0 || !bool.TryParse(args[0], out var parsed) || parsed;
        return new CmdResult(true, SimulationTestDriver.SetFailed(failed));
    }
}

public sealed class SimDamageCmd : AbstractConsoleCmd
{
    public override string CmdName => "simdamage";
    public override string Args => "<amount:int>";
    public override string Description => "Lower the local player's real HP outside combat (test helper).";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (args.Length != 1 || !int.TryParse(args[0], out var amount) || amount < 0)
        {
            return new CmdResult(false, "usage: simdamage <amount>");
        }
        return new CmdResult(SimulationTestDriver.DamageLocalPlayerDeferred(amount), true, $"damaged {amount}");
    }
}

public sealed class SimResetCmd : AbstractConsoleCmd
{
    public override string CmdName => "simreset";
    public override string Args => "";
    public override string Description => "Reset per-act simulation progress (wins/pool/failed).";
    public override bool IsNetworked => false;
    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        var runState = issuingPlayer?.RunState;
        var mod = SimulationState.Get(runState);
        if (mod == null)
        {
            return new CmdResult(false, "no simulation modifier");
        }
        mod.NormalWins = 0;
        mod.EliteWins = 0;
        mod.BossWins = 0;
        mod.BossPool = "";
        mod.ClearFailed();
        return new CmdResult(true, "simulation progress reset");
    }
}
