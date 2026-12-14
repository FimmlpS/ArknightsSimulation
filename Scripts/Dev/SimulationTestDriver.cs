using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ArknightsSimulation.Scripts.Simulation;
using ArknightsSimulation.Scripts.UI;

namespace ArknightsSimulation.Scripts.Dev;

/// <summary>
/// Small in-process driver used by the game's scenario runner and the sim* console commands.
/// </summary>
public static class SimulationTestDriver
{
    // The proceed button itself now enters the hub.
    public const string EnterButtonName = "ProceedButton";

    public static async Task EnterHubAsync()
    {
        SimulationTransition.Active = true;
        var rm = RunManager.Instance;
        SimulationState.Ensure(rm.DebugOnlyGetState());
        NOverlayStack.Instance?.Clear();
        NMapScreen.Instance?.Close(animateOut: false);
        await rm.FadeOut();
        await rm.EnterRoom(new EventRoom(ModelDb.Event<SimulationHub>()));
        await rm.FadeIn();
    }

    public static async Task LeaveHubAsync()
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        if (runState?.CurrentRoom is EventRoom room && room.LocalMutableEvent is SimulationHub hub)
        {
            hub.VoteLeave(); await Task.CompletedTask;
        }
    }

    public static bool EnterBossBattle()
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        if (runState?.CurrentRoom is not EventRoom room || room.LocalMutableEvent is not SimulationHub hub)
        {
            return false;
        }
        hub.VoteBossBattle();
        return true;
    }

    public static bool ClickRewardsEntry()
    {
        if (NOverlayStack.Instance?.Peek() is not NRewardsScreen screen)
        {
            return false;
        }
        var button = screen.GetNodeOrNull<NProceedButton>(EnterButtonName);
        if (button == null || !button.IsEnabled)
        {
            return false;
        }
        button.EmitSignal(NClickableControl.SignalName.Released, button);
        return true;
    }

    public static string Describe()
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        if (runState == null)
        {
            return "no run";
        }

        var sb = new StringBuilder();
        sb.Append($"act={runState.CurrentActIndex} room={runState.CurrentRoom?.RoomType.ToString() ?? "null"}");
        sb.Append($" combat={MegaCrit.Sts2.Core.Combat.CombatManager.Instance.IsInProgress}");
        sb.Append($" overlay={NOverlayStack.Instance?.Peek()?.GetType().Name ?? "null"}");

        var mod = SimulationState.Get(runState);
        var me = LocalContext.GetMe(runState);
        if (mod != null && me != null)
        {
            sb.Append($" tokens={SimulationState.GetTokens(runState, me)}");
            sb.Append($" wins={mod.NormalWins}/{mod.EliteWins}/{mod.BossWins}");
            sb.Append($" failed={mod.AnyFailed(runState.CurrentActIndex)}");
            sb.Append($" failedTypes={mod.NormalFailed}/{mod.EliteFailed}/{mod.BossFailed}");
            sb.Append($" pool='{mod.BossPool}'");
        }
        if (me?.Creature != null)
        {
            sb.Append($" hp={me.Creature.CurrentHp}/{me.Creature.MaxHp}");
        }

        if (NOverlayStack.Instance?.Peek() is NRewardsScreen screen)
        {
            var button = screen.GetNodeOrNull<NProceedButton>(EnterButtonName);
            sb.Append($" proceed={button != null} enabled={button?.IsEnabled ?? false}");
        }

        var hub = (runState.CurrentRoom as EventRoom)?.LocalMutableEvent as SimulationHub;
        sb.Append($" hub={hub != null}");
        return sb.ToString();
    }

    public static string AddTokens(int amount)
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        var me = runState == null ? null : LocalContext.GetMe(runState);
        if (runState == null || me == null)
        {
            return "no run";
        }
        SimulationState.AddTokens(runState, me, amount);
        return $"tokens={SimulationState.GetTokens(runState, me)}";
    }

    public static string SetFailed(bool failed)
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        var mod = SimulationState.Get(runState);
        if (mod == null)
        {
            return "no modifier";
        }
        if (failed)
        {
            var actIndex = runState!.CurrentActIndex;
            mod.MarkFailed(RoomType.Monster, actIndex);
            mod.MarkFailed(RoomType.Elite, actIndex);
            mod.MarkFailed(RoomType.Boss, actIndex);
        }
        else
        {
            mod.ClearFailed();
        }
        return $"failed={mod.AnyFailed(runState!.CurrentActIndex)}";
    }

    public static string MoveMouse(float designX, float designY)
    {
        var viewport = NGame.Instance?.GetViewport();
        if (viewport == null)
        {
            return "no viewport";
        }
        var size = viewport.GetVisibleRect().Size;
        var pos = new Vector2(designX / 1920f, designY / 1080f) * size;
        Input.WarpMouse(new Vector2(designX / 1920f, designY / 1080f)
            * viewport.GetWindow().Size);
        Input.ParseInputEvent(new InputEventMouseMotion
        {
            Position = pos,
            GlobalPosition = pos
        });
        return $"mouse=({pos.X:0},{pos.Y:0})";
    }

    public static string ClickMouse(float designX, float designY)
    {
        var viewport = NGame.Instance?.GetViewport();
        if (viewport == null)
        {
            return "no viewport";
        }
        var size = viewport.GetVisibleRect().Size;
        var pos = new Vector2(designX / 1920f, designY / 1080f) * size;
        Input.WarpMouse(new Vector2(designX / 1920f, designY / 1080f)
            * viewport.GetWindow().Size);
        Input.ParseInputEvent(new InputEventMouseButton
        {
            Position = pos,
            GlobalPosition = pos,
            ButtonIndex = MouseButton.Left,
            Pressed = true
        });
        Input.ParseInputEvent(new InputEventMouseButton
        {
            Position = pos,
            GlobalPosition = pos,
            ButtonIndex = MouseButton.Left,
            Pressed = false
        });
        return $"click=({pos.X:0},{pos.Y:0})";
    }

    public static SimulationHubNode? FindHubNode()
    {
        var tree = Engine.GetMainLoop() as SceneTree;
        return tree?.Root.FindChild("SimulationHub", recursive: true, owned: false) as SimulationHubNode;
    }

    public static bool DebugHover(string target)
    {
        var node = FindHubNode();
        if (node == null)
        {
            return false;
        }
        node.DebugHover(target);
        return true;
    }

    public static bool DebugOpenShop()
    {
        var node = FindHubNode();
        if (node == null)
        {
            return false;
        }
        node.DebugOpenShop();
        return true;
    }

    public static string DebugBuy(string target)
    {
        return FindHubNode()?.DebugBuy(target) ?? "hub node not found";
    }

    public static string DebugRefreshShop()
    {
        return FindHubNode()?.DebugRefresh() ?? "hub node not found";
    }

    public static async Task<string> PlayFromHandAsync(string idOrIndex)
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        var me = runState == null ? null : LocalContext.GetMe(runState);
        if (me == null)
        {
            return "no player";
        }

        var hand = MegaCrit.Sts2.Core.Entities.Cards.PileType.Hand.GetPile(me).Cards;
        MegaCrit.Sts2.Core.Models.CardModel? card = null;
        if (int.TryParse(idOrIndex, out var index) && index >= 0 && index < hand.Count)
        {
            card = hand[index];
        }
        else
        {
            card = hand.FirstOrDefault(c => c.Id.Entry.Equals(idOrIndex, System.StringComparison.OrdinalIgnoreCase));
        }
        if (card == null)
        {
            return "card not in hand";
        }

        await CardCmd.AutoPlay(new ThrowingPlayerChoiceContext(), card, null);
        return $"played {card.Id.Entry}";
    }

    public static async Task DamageLocalPlayerDeferred(int amount)
    {
        var runState = RunManager.Instance.DebugOnlyGetState();
        var me = runState == null ? null : LocalContext.GetMe(runState);
        if (me?.Creature == null)
        {
            return;
        }
        await CreatureCmd.SetCurrentHp(me.Creature, System.Math.Max(1, me.Creature.CurrentHp - amount));
    }
}
