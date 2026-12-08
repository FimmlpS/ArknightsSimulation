using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.Patches;

/// <summary>Injects the run-lifetime simulation modifier into every new run.</summary>
[HarmonyPatch(typeof(RunState), nameof(RunState.CreateForNewRun))]
internal static class RunStateCreateModifierPatch
{
    [HarmonyPrefix]
    private static void Prefix(ref IReadOnlyList<ModifierModel> modifiers)
    {
        if (modifiers.Any(m => m is SimulationModifier))
        {
            return;
        }
        modifiers = modifiers.Append(ModelDb.Modifier<SimulationModifier>().ToMutable()).ToList();
    }
}

/// <summary>Redirects the hub's custom event layout to the mod folder.</summary>
[HarmonyPatch(typeof(EventModel), nameof(EventModel.CreateScene))]
internal static class HubScenePatch
{
    private const string HubScenePath = "res://ArknightsSimulation/scenes/events/simulation_hub.tscn";

    [HarmonyPrefix]
    private static bool Prefix(EventModel __instance, ref PackedScene __result)
    {
        if (__instance is not SimulationHub)
        {
            return true;
        }
        __result = PreloadManager.Cache.GetScene(HubScenePath);
        return false;
    }
}

/// <summary>Adds the "enter simulation" button above the boss reward screen's proceed button.</summary>
[HarmonyPatch(typeof(NRewardsScreen), "_Ready")]
internal static class RewardsEntryButtonPatch
{
    internal const string ButtonName = "ArknightsSimulationEnterSimulation";

    [HarmonyPostfix]
    private static void Postfix(NRewardsScreen __instance)
    {
        var runState = AccessTools.FieldRefAccess<NRewardsScreen, IRunState>("_runState")(__instance);
        var isTerminal = AccessTools.FieldRefAccess<NRewardsScreen, bool>("_isTerminal")(__instance);
        if (!isTerminal || runState?.CurrentRoom?.RoomType != RoomType.Boss)
        {
            return;
        }
        if (!IsFinalBossRoom(runState))
        {
            return;
        }
        // Multiplayer entry voting is not implemented yet; keep the normal proceed flow there.
        if (runState.Players.Count > 1)
        {
            return;
        }
        if (SimulationState.Get(runState) == null)
        {
            return;
        }
        if (__instance.GetNodeOrNull<NProceedButton>(ButtonName) != null)
        {
            return;
        }

        var button = PreloadManager.Cache.GetScene("res://scenes/ui/proceed_button.tscn")
            .Instantiate<NProceedButton>();
        button.Name = ButtonName;
        __instance.AddChildSafely(button);
        button.Initialize(runState);
        button.UpdateText(new LocString("events", "ARKNIGHTSSIMULATION-SIMULATION_HUB.enter_button"));
        button.SetPulseState(false);
        button.Position = button.GetViewport().GetVisibleRect().Size * new Vector2(1983f / 1920f, 610f / 1080f);
        button.SetMeta("sim_shown", false);
        button.Disable();
        button.Connect(NClickableControl.SignalName.Released,
            Callable.From<NButton>(_ => OnPressed(__instance)));
        RefreshButton(__instance);
    }

    private static bool IsFinalBossRoom(IRunState runState)
    {
        var map = runState.Map;
        if (map == null)
        {
            return true;
        }

        if (runState.CurrentMapPoint is { } currentPoint &&
            currentPoint.Children.Any(child => child.PointType == MapPointType.Boss))
        {
            return false;
        }

        var act = runState.Act;
        if (act.SecondBossEncounter != null)
        {
            if (runState.CurrentRoom is CombatRoom room && room.Encounter.Id == act.BossEncounter.Id)
            {
                return false;
            }
            if (map.SecondBossMapPoint != null && runState.CurrentMapPoint == map.BossMapPoint)
            {
                return false;
            }
        }

        var finalPoint = map.SecondBossMapPoint ?? map.BossMapPoint;
        if (finalPoint != null && runState.CurrentMapPoint != null &&
            (runState.CurrentMapPoint == map.BossMapPoint ||
             runState.CurrentMapPoint == map.SecondBossMapPoint))
        {
            return runState.CurrentMapPoint == finalPoint;
        }
        return true;
    }

    private static void OnPressed(NRewardsScreen screen)
    {
        var proceed = screen.GetNodeOrNull<NProceedButton>("ProceedButton");
        if (proceed == null || !proceed.IsEnabled)
        {
            return;
        }
        TaskHelper.RunSafely(EnterHubAsync());
    }

    private static async Task EnterHubAsync()
    {
        SimulationTransition.Active = true;
        var rm = RunManager.Instance;
        NOverlayStack.Instance?.Clear();
        NMapScreen.Instance?.Close(animateOut: false);
        await rm.FadeOut();
        await rm.EnterRoom(new EventRoom(ModelDb.Event<SimulationHub>()));
        await rm.FadeIn();
    }

    private static Vector2 ShowPosition(NProceedButton button)
    {
        var viewport = button.GetViewport().GetVisibleRect().Size;
        return new Vector2(1583f / 1920f, 610f / 1080f) * viewport;
    }

    private static Vector2 HidePosition(NProceedButton button)
    {
        var viewport = button.GetViewport().GetVisibleRect().Size;
        return ShowPosition(button) + new Vector2(400f / 1920f, 0f) * viewport;
    }

    private static void KillPositionTween(NProceedButton button)
    {
        var tween = AccessTools.FieldRefAccess<NProceedButton, Tween>("_animTween")(button);
        tween?.Kill();
    }

    internal static void RefreshButton(NRewardsScreen screen)
    {
        var button = screen.GetNodeOrNull<NProceedButton>(ButtonName);
        if (button == null)
        {
            return;
        }

        var proceed = screen.GetNodeOrNull<NProceedButton>("ProceedButton");
        var shouldEnable = proceed != null && proceed.IsEnabled;
        var shown = button.HasMeta("sim_shown") && button.GetMeta("sim_shown").AsBool();

        if (shouldEnable)
        {
            if (shown)
            {
                return;
            }
            button.Position = HidePosition(button);
            if (!button.IsEnabled)
            {
                button.Enable();
            }
            KillPositionTween(button);
            var tween = button.CreateTween();
            tween.TweenProperty(button, "position", ShowPosition(button), 0.5)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            button.SetMeta("sim_shown", true);
        }
        else
        {
            if (!shown)
            {
                return;
            }
            if (button.IsEnabled)
            {
                button.Disable();
            }
            KillPositionTween(button);
            var tween = button.CreateTween();
            tween.TweenProperty(button, "position", HidePosition(button), 0.8)
                .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
            button.SetMeta("sim_shown", false);
        }
    }
}

[HarmonyPatch(typeof(NRewardsScreen), "TryEnableProceedButton")]
internal static class RewardsProceedEnablePatch
{
    [HarmonyPostfix]
    private static void Postfix(NRewardsScreen __instance)
    {
        RewardsEntryButtonPatch.RefreshButton(__instance);
    }
}
