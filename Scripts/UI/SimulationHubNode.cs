using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.ScreenContext;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Rooms;
using ArknightsSimulation.Scripts.Simulation;

namespace ArknightsSimulation.Scripts.UI;

public partial class SimulationHubNode : Control, ICustomEventNode
{
    private sealed class MachineUi
    {
        public required string Title;
        public required string Subtitle;
        public required Control Root;
        public required Node2D? Silhouette;
        public required Button Hit;
        public bool Interactable;
    }

    private static readonly Color Teal = new(0.29f, 0.88f, 0.69f);
    private static readonly Color TealDim = new(0.10f, 0.42f, 0.34f);
    private static readonly Color Gold = new(0.80f, 0.69f, 0.47f);
    private static readonly Color TextSoft = new(0.76f, 0.84f, 0.80f);
    private static readonly Color PanelBg = new(0.015f, 0.065f, 0.055f, 0.97f);
    private static readonly Color RaisedBg = new(0.035f, 0.115f, 0.095f, 0.96f);

    private static ShaderMaterial? _whiteMaterial;
    private static ShaderMaterial? _scanlineMaterial;
    private static readonly Font? BodyFont =
        ResourceLoader.Load<Font>("res://themes/fonts/zhs/source_han_serif_sc_medium_shared.tres");
    private static readonly Font? TitleFont =
        ResourceLoader.Load<Font>("res://themes/fonts/zhs/source_han_serif_sc_bold_shared.tres");

    private SimulationHub? _hub;
    private NProceedButton? _leaveButton;
    private Label? _tokenLabel;
    private Label? _shopStatus;
    private Panel? _shopOverlay;
    private ColorRect? _shopBackdrop;
    private Node2D? _closureSilhouette;
    private Button? _closureHit;
    private readonly List<MachineUi> _machines = [];

    public IScreenContext CurrentScreenContext => this;

    public Control? DefaultFocusedControl => _leaveButton;

    public void Initialize(EventModel eventModel)
    {
        _hub = eventModel as SimulationHub;
    }

    public override void _Ready()
    {
        if (_hub?.Owner == null)
        {
            return;
        }

        var mod = _hub.Modifier;
        if (mod != null)
        {
            SimulationState.ResetForAct(mod, _hub.Owner!.RunState.CurrentActIndex);
        }

        BuildBackground();
        BuildHeader();
        BuildPlayers();
        BuildClosure();
        BuildMachines();
        BuildLeaveButton();

        var owner = _hub.Owner;
        if (mod != null && owner != null &&
            mod.AnyFailed(owner.RunState.CurrentActIndex) &&
            !mod.HasFailureDialogueShown(owner))
        {
            mod.MarkFailureDialogueShown(owner);
            var timer = GetTree().CreateTimer(1.2);
            timer.Timeout += ShowFailureDialogue;
        }

        if (SimulationVictoryTransition.Active)
        {
            var timer = GetTree().CreateTimer(0.7);
            timer.Timeout += () => TaskHelper.RunSafely(SimulationVictoryTransition.Reveal(1.5f));
        }
    }

    private void ShowFailureDialogue()
    {
        if (_closureHit == null)
        {
            return;
        }
        var bubble = NSpeechBubbleVfx.Create(
            new LocString("events", "ARKNIGHTSSIMULATION-SIMULATION_HUB.failure_dialogue")
                .GetFormattedText(),
            DialogueSide.Right,
            _closureHit.GlobalPosition + new Vector2(170, 90),
            6.0,
            VfxColor.Blue);
        if (bubble != null)
        {
            AddChild(bubble);
        }
    }

    private void BuildBackground()
    {
        try
        {
            var runState = _hub!.Owner!.RunState;
            var path = runState.CurrentActIndex switch
            {
                0 => "res://images/rooms/overgrowth/overgrowth_00.png",
                1 => "res://images/rooms/hive/hive_00.png",
                2 => "res://images/rooms/glory/glory_00.png",
                _ => null
            };
            var texture = path == null ? null : ResourceLoader.Load<Texture2D>(path);
            if (texture != null)
            {
                var background = new TextureRect
                {
                    Texture = texture,
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                    MouseFilter = MouseFilterEnum.Ignore
                };
                background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
                AddChild(background);
                MoveChild(background, 0);
            }
        }
        catch (Exception e)
        {
            GD.PushWarning($"[ArknightsSimulation] hub background failed: {e.Message}");
        }

        var dim = new ColorRect { Color = new Color(0f, 0f, 0f, 0.42f) };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        dim.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(dim);
    }

    private void BuildHeader()
    {
        var title = AddLabel("模拟域", new Vector2(84, 132), 44, TitleFont);
        title.AddThemeColorOverride("font_color", new Color(1f, 0.92f, 0.72f));

        var tokenTexture = ResourceLoader.Load<Texture2D>(
            "res://ArknightsSimulation/images/ui/simulation_token.png");
        var tokenIcon = new TextureRect
        {
            Texture = tokenTexture,
            Position = new Vector2(642, 144),
            Size = tokenTexture?.GetSize() ?? new Vector2(128, 128),
            Scale = Vector2.One * (40f / Math.Max(1f, tokenTexture?.GetWidth() ?? 128f)),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(tokenIcon);

        _tokenLabel = AddLabel($"模拟代币  {_hub!.Tokens}", new Vector2(690, 146), 28);
        _tokenLabel.Size = new Vector2(360, 44);
    }

    private void BuildPlayers()
    {
        var players = _hub!.Owner!.RunState.Players;
        var columns = Mathf.CeilToInt(Mathf.Sqrt(Math.Max(1, players.Count)));
        var origin = new Vector2(430f, 800f);

        for (var i = 0; i < players.Count; i++)
        {
            var row = i / columns;
            var column = i % columns;
            try
            {
                var character = players[i].Character;
                var scene = PreloadManager.Cache.GetScene(character.MerchantAnimPath);
                var merchant = scene.Instantiate<NMerchantCharacter>();
                merchant.Position = origin + new Vector2(-column * 235f, -row * 50f);
                merchant.Scale = Vector2.One * 0.6f;
                AddChild(merchant);
            }
            catch (Exception e)
            {
                GD.PushWarning($"[ArknightsSimulation] merchant visual failed: {e.Message}");
            }
        }
    }

    private void BuildClosure()
    {
        var wrapper = new Control
        {
            Position = new Vector2(840, 300),
            Size = new Vector2(360, 520),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(wrapper);

        Node2D? closure = null;
        try
        {
            var scene = PreloadManager.Cache.GetScene("res://ArknightsSimulation/scenes/closure_merchant.tscn");
            closure = scene.Instantiate() as Node2D;
            if (closure != null)
            {
                closure.Position = new Vector2(180, 500);
                closure.Scale = new Vector2(-0.585f, 0.585f);
                wrapper.AddChild(closure);
                this.RunWhenSpineReady(new MegaSprite(closure),
                    state => state.SetAnimation("relaxed_loop", true));
            }
        }
        catch (Exception e)
        {
            GD.PushWarning($"[ArknightsSimulation] closure scene failed: {e.Message}");
        }

        if (closure != null)
        {
            _closureSilhouette = CreateSilhouette(closure, wrapper, "relaxed_loop");
        }

        var hit = new Button
        {
            Flat = true,
            Position = new Vector2(20, 40),
            Size = new Vector2(320, 470),
            Modulate = new Color(1f, 1f, 1f, 0.01f)
        };
        wrapper.AddChild(hit);
        _closureHit = hit;
        hit.MouseEntered += () =>
        {
            if (_closureSilhouette != null)
            {
                _closureSilhouette.Visible = true;
            }
            ShowClosureTip(hit);
        };
        hit.MouseExited += () =>
        {
            if (_closureSilhouette != null)
            {
                _closureSilhouette.Visible = false;
            }
            NHoverTipSet.Remove(hit);
        };
        hit.Pressed += ShowShop;
    }

    private void ShowClosureTip(Control owner)
    {
        var tip = new HoverTip(
            new LocString("events", "ARKNIGHTSSIMULATION-SIMULATION_HUB.title"),
            new LocString("events", "ARKNIGHTSSIMULATION-SIMULATION_HUB.shop_hint"));
        var set = NHoverTipSet.CreateAndShow(owner, tip);
        set?.SetAlignment(owner, HoverTipAlignment.Right);
    }

    private void BuildMachines()
    {
        var mod = _hub!.Modifier;
        var actIndex = _hub.Owner!.RunState.CurrentActIndex;
        var bossRemaining = _hub.RemainingBosses;
        var multi = mod == null
            ? 1m
            : 1m + SimulationScaling.PerWin * mod.BossWins;

        AddMachine("普通作战", "剩余 0 场", new Vector2(1500, 170),
            "res://ArknightsSimulation/scenes/sim_machine_normal_enemy.tscn",
            0, 1m, mod?.IsFailed(RoomType.Monster, actIndex) ?? false, null, 0.55f);

        AddMachine("精英作战", "剩余 0 场", new Vector2(1500, 420),
            "res://ArknightsSimulation/scenes/sim_machine_elite_enemy.tscn",
            0, 1m, mod?.IsFailed(RoomType.Elite, actIndex) ?? false, null, 0.55f);

        var bossFailed = mod?.IsFailed(RoomType.Boss, actIndex) ?? false;
        var bossSubtitle = bossFailed
            ? "作战失败，入口已封锁"
            : bossRemaining > 0
                ? $"剩余 {bossRemaining} 场"
                : "已无更多敌人以供挑战";
        AddMachine("BOSS 作战", bossSubtitle, new Vector2(1500, 670),
            "res://ArknightsSimulation/scenes/sim_machine_boss_enemy.tscn",
            bossRemaining, multi, bossFailed, () => _hub.VoteBossBattle(), 0.85f);
    }

    private void AddMachine(string title, string subtitle, Vector2 position, string scenePath,
        int remaining, decimal multiplier, bool failed, Action? onClick, float visualScale)
    {
        var root = new Control
        {
            Position = position,
            Size = new Vector2(300, 280),
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(root);

        Node2D? visualsNode = null;
        try
        {
            var scene = PreloadManager.Cache.GetScene(scenePath);
            var machine = scene.Instantiate<Node2D>();
            machine.Position = new Vector2(150, 220);
            root.AddChild(machine);
            if (machine.GetNodeOrNull("Visuals") is Node2D visuals)
            {
                visualsNode = visuals;
                visuals.Scale *= visualScale;
                this.RunWhenSpineReady(new MegaSprite(visuals),
                    state => state.SetAnimation("Idle", true));
            }
        }
        catch (Exception e)
        {
            GD.PushWarning($"[ArknightsSimulation] machine {title} failed: {e.Message}");
        }

        var interactable = onClick != null && remaining > 0 && !failed;
        if (!interactable)
        {
            root.Modulate = new Color(0.55f, 0.55f, 0.58f, 0.9f);
        }

        var silhouette = visualsNode == null
            ? null
            : CreateSilhouette(visualsNode, visualsNode.GetParent<Node2D>(), "Idle");

        var hit = new Button
        {
            Flat = true,
            Position = new Vector2(0, 10),
            Size = new Vector2(300, 230),
            Modulate = new Color(1f, 1f, 1f, 0.01f),
            Disabled = !interactable
        };
        root.AddChild(hit);
        hit.MouseEntered += () =>
        {
            if (interactable && silhouette != null)
            {
                silhouette.Visible = true;
            }
        };
        hit.MouseExited += () =>
        {
            if (silhouette != null)
            {
                silhouette.Visible = false;
            }
        };
        if (onClick != null)
        {
            hit.Pressed += onClick;
        }

        var tipPanel = new Panel
        {
            Position = new Vector2(-330, 70),
            Size = new Vector2(320, 116)
        };
        tipPanel.AddThemeStyleboxOverride("panel", TerminalStyle(RaisedBg, TealDim, 1, 4));
        root.AddChild(tipPanel);

        AddText(tipPanel, title, new Vector2(12, 8), 23, Teal,
            HorizontalAlignment.Right, new Vector2(296, 30), TitleFont);
        AddText(tipPanel, subtitle, new Vector2(12, 42), 17, TextSoft,
            HorizontalAlignment.Right, new Vector2(296, 26));
        AddText(tipPanel, $"难度 ×{multiplier:0.00} ｜ 代币 ×{multiplier:0.00}",
            new Vector2(12, 70), 15, new Color(0.58f, 0.72f, 0.66f),
            HorizontalAlignment.Right, new Vector2(296, 24));

        var connector = new ColorRect
        {
            Position = new Vector2(-10, 128),
            Size = new Vector2(150, 2),
            Color = new Color(Teal.R, Teal.G, Teal.B, 0.55f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        root.AddChild(connector);
        var connectorTip = new ColorRect
        {
            Position = new Vector2(138, 124),
            Size = new Vector2(10, 10),
            Color = new Color(Teal.R, Teal.G, Teal.B, 0.8f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        root.AddChild(connectorTip);

        _machines.Add(new MachineUi
        {
            Title = title,
            Subtitle = subtitle,
            Root = root,
            Silhouette = silhouette,
            Hit = hit,
            Interactable = interactable
        });
    }

    private void BuildLeaveButton()
    {
        var button = PreloadManager.Cache.GetScene("res://scenes/ui/proceed_button.tscn")
            .Instantiate<NProceedButton>();
        AddChild(button);
        button.Initialize(_hub!.Owner!.RunState);
        button.UpdateText(new LocString(
            "events", "ARKNIGHTSSIMULATION-SIMULATION_HUB.leave_button"));
        button.SetPulseState(false);
        button.Position = LeaveHidePosition(button);
        button.Disable();
        button.Connect(NClickableControl.SignalName.Released,
            Callable.From<NButton>(_ => TaskHelper.RunSafely(LeaveAsync())));
        _leaveButton = button;
        AttachButtonHover(button, 1.025f, 1.06f);

        button.Enable();
        var tween = button.CreateTween();
        tween.TweenProperty(button, "position", LeaveShowPosition(button), 0.5)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
    }

    private static Vector2 LeaveShowPosition(Control button)
    {
        var viewport = button.GetViewport().GetVisibleRect().Size;
        return new Vector2(1500f / 1920f, 940f / 1080f) * viewport;
    }

    private static Vector2 LeaveHidePosition(Control button)
    {
        var viewport = button.GetViewport().GetVisibleRect().Size;
        return LeaveShowPosition(button) + new Vector2(400f / 1920f, 0f) * viewport;
    }

    private async Task LeaveAsync()
    {
        if (_leaveButton == null)
        {
            return;
        }
        _leaveButton.Disable();
        var tween = _leaveButton.CreateTween();
        tween.TweenProperty(_leaveButton, "position", LeaveHidePosition(_leaveButton), 0.4)
            .SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Expo);
        await ToSignal(tween, Tween.SignalName.Finished);
        _hub?.VoteLeave();
    }

    private void ShowShop()
    {
        if (_closureSilhouette != null)
        {
            _closureSilhouette.Visible = false;
        }
        foreach (var machine in _machines)
        {
            if (machine.Silhouette != null)
            {
                machine.Silhouette.Visible = false;
            }
        }

        if (_shopBackdrop == null)
        {
            _shopBackdrop = new ColorRect
            {
                Color = new Color(0.01f, 0.03f, 0.025f, 0.84f),
                MouseFilter = MouseFilterEnum.Stop
            };
            _shopBackdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(_shopBackdrop);
        }

        if (_shopOverlay == null)
        {
            _shopOverlay = new Panel
            {
                Position = new Vector2(250, 130),
                Size = new Vector2(1420, 820)
            };
            _shopOverlay.AddThemeStyleboxOverride("panel", TerminalStyle(PanelBg, Teal, 2, 0));
            AddChild(_shopOverlay);

            AddBracket(_shopOverlay, new Vector2(0, 0), true, true);
            AddBracket(_shopOverlay, new Vector2(1420, 0), false, true);
            AddBracket(_shopOverlay, new Vector2(0, 820), true, false);
            AddBracket(_shopOverlay, new Vector2(1420, 820), false, false);

            var scan = new ColorRect
            {
                Position = Vector2.Zero,
                Size = new Vector2(1420, 820),
                MouseFilter = MouseFilterEnum.Ignore,
                Material = ScanlineMaterial()
            };
            _shopOverlay.AddChild(scan);
        }

        _shopStatus = null;
        foreach (var child in _shopOverlay.GetChildren())
        {
            if (child is not ColorRect { Material: ShaderMaterial } &&
                !child.Name.ToString().StartsWith("Bracket"))
            {
                child.QueueFree();
            }
        }

        var player = _hub!.Owner!;
        var mod = _hub.Modifier;
        if (mod == null)
        {
            return;
        }

        AddText(_shopOverlay, "可露希尔购物平台", new Vector2(52, 24), 34, Gold,
            HorizontalAlignment.Left, null, TitleFont);
        AddText(_shopOverlay, $"模拟代币 {_hub.Tokens}",
            new Vector2(1060, 30), 26, Teal, HorizontalAlignment.Right, new Vector2(300, 40));

        var line = new ColorRect
        {
            Position = new Vector2(52, 78),
            Size = new Vector2(1316, 2),
            Color = new Color(Teal.R, Teal.G, Teal.B, 0.35f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        _shopOverlay.AddChild(line);

        _shopStatus = AddText(_shopOverlay, "", new Vector2(52, 804), 18, new Color(0.86f, 0.55f, 0.45f),
            HorizontalAlignment.Left, new Vector2(900, 28));

        var state = SimulationShop.Parse(mod.ShopState);
        for (var i = 0; i < SimulationShop.RelicSlots; i++)
        {
            var slot = i;
            var relic = SimulationShop.Resolve(state[i]);
            var panel = new Panel
            {
                Position = new Vector2(54 + i * 330, 104),
                Size = new Vector2(300, 300)
            };
            panel.AddThemeStyleboxOverride("panel", TerminalStyle(RaisedBg, TealDim, 1, 4));
            _shopOverlay.AddChild(panel);

            if (relic != null)
            {
                var relicNode = NRelic.CreateNonNull(relic, NRelic.IconSize.Large);
                relicNode.Position = new Vector2(88, 16);
                relicNode.Size = new Vector2(124, 124);
                relicNode.PivotOffset = relicNode.Size * 0.5f;
                panel.AddChild(relicNode);

                AddText(panel, relic.Title.GetFormattedText(), new Vector2(12, 152), 20,
                    new Color(0.94f, 0.90f, 0.78f), HorizontalAlignment.Center, new Vector2(276, 30));
                AddText(panel, $"{SimulationShop.PriceFor(relic.Rarity)} 代币",
                    new Vector2(12, 188), 21, Teal, HorizontalAlignment.Center, new Vector2(276, 28));

                var buy = new Button
                {
                    Flat = true,
                    Position = Vector2.Zero,
                    Size = new Vector2(300, 300),
                    Modulate = new Color(1, 1, 1, 0.01f)
                };
                panel.AddChild(buy);
                buy.MouseEntered += () =>
                {
                    AnimateHover(relicNode, 1.15f, 1.08f);
                    var set = NHoverTipSet.CreateAndShow(buy, relic.HoverTips);
                    set?.SetAlignment(panel, HoverTipAlignment.Right);
                };
                buy.MouseExited += () =>
                {
                    AnimateHover(relicNode, 1f, 1f);
                    NHoverTipSet.Remove(buy);
                };
                buy.Pressed += () => TryBuyRelic(slot, relic,
                    SimulationShop.PriceFor(relic.Rarity));
            }
            else
            {
                AddText(panel, "已售出", new Vector2(12, 112), 23, TealDim,
                    HorizontalAlignment.Center, new Vector2(276, 36));
                AddText(panel, "战斗后补货", new Vector2(12, 154), 17, TextSoft,
                    HorizontalAlignment.Center, new Vector2(276, 30));
            }
        }

        var healSold = SimulationShop.HealSold(mod, player);
        var healPanel = new Panel
        {
            Position = new Vector2(1050, 104),
            Size = new Vector2(310, 170)
        };
        healPanel.AddThemeStyleboxOverride("panel", TerminalStyle(RaisedBg, TealDim, 1, 4));
        _shopOverlay.AddChild(healPanel);
        var crossA = new ColorRect
        {
            Position = new Vector2(36, 56),
            Size = new Vector2(72, 16),
            Color = new Color(0.85f, 0.42f, 0.38f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var crossB = new ColorRect
        {
            Position = new Vector2(64, 28),
            Size = new Vector2(16, 72),
            Color = new Color(0.85f, 0.42f, 0.38f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        healPanel.AddChild(crossA);
        healPanel.AddChild(crossB);
        AddText(healPanel, healSold ? "已售出" : "恢复 35% 生命",
            new Vector2(128, 34), 21, healSold ? TealDim : new Color(0.94f, 0.90f, 0.78f),
            HorizontalAlignment.Left, new Vector2(170, 30));
        AddText(healPanel, healSold ? "战斗后补货" : $"{SimulationShop.HealCost} 代币",
            new Vector2(128, 72), 19, Teal, HorizontalAlignment.Left, new Vector2(170, 28));
        if (!healSold)
        {
            var healHit = new Button
            {
                Flat = true,
                Position = Vector2.Zero,
                Size = new Vector2(310, 170),
                Modulate = new Color(1, 1, 1, 0.01f)
            };
            healPanel.AddChild(healHit);
            healHit.MouseEntered += () => AnimateHover(healPanel, 1.03f, 1.10f);
            healHit.MouseExited += () => AnimateHover(healPanel, 1f, 1f);
            healHit.Pressed += TryBuyHeal;
        }

        for (var i = 0; i < SimulationShop.CardSlots; i++)
        {
            var slot = i;
            var card = SimulationShop.ResolveCard(SimulationShop.CardEntry(mod, player, i));
            var cardPanel = new Panel
            {
                Position = new Vector2(54 + i * 250, 420),
                Size = new Vector2(220, 300)
            };
            cardPanel.AddThemeStyleboxOverride("panel", TerminalStyle(RaisedBg, TealDim, 1, 4));
            _shopOverlay.AddChild(cardPanel);

            if (card != null)
            {
                var mutable = player.RunState.CreateCard(card, player);
                var cardNode = NCard.Create(mutable);
                Control? cardVisual = null;
                if (cardNode != null)
                {
                    cardVisual = new Control
                    {
                        Position = Vector2.Zero,
                        Size = new Vector2(220, 300),
                        MouseFilter = MouseFilterEnum.Ignore
                    };
                    cardPanel.AddChild(cardVisual);
                    cardVisual.AddChild(cardNode);
                    cardNode.UpdateVisuals(PileType.None, CardPreviewMode.Normal);
                    const float cardWidth = 300f;
                    const float cardHeight = 422f;
                    var scale = Math.Min(200f / cardWidth, 220f / cardHeight);
                    cardNode.Scale = Vector2.One * scale;
                    cardNode.Position = new Vector2(
                        (220f - cardWidth * scale) * 0.5f + 150f * scale,
                        8f + 211f * scale);
                    IgnoreMouse(cardNode);
                }
                AddText(cardPanel, $"{SimulationShop.CardPriceFor(card.Rarity)} 代币",
                    new Vector2(10, 240), 19, Teal, HorizontalAlignment.Center, new Vector2(200, 26));

                var buy = new Button
                {
                    Flat = true,
                    Position = Vector2.Zero,
                    Size = new Vector2(220, 300),
                    Modulate = new Color(1, 1, 1, 0.01f)
                };
                cardPanel.AddChild(buy);
                buy.MouseEntered += () =>
                {
                    if (cardVisual != null)
                    {
                        AnimateHover(cardVisual, 1.10f, 1.06f);
                    }
                    var set = NHoverTipSet.CreateAndShow(buy, mutable.HoverTips);
                    set?.SetAlignment(cardPanel, HoverTipAlignment.Right);
                };
                buy.MouseExited += () =>
                {
                    if (cardVisual != null)
                    {
                        AnimateHover(cardVisual, 1f, 1f);
                    }
                    NHoverTipSet.Remove(buy);
                };
                buy.Pressed += () => TryBuyCard(slot, mutable,
                    SimulationShop.CardPriceFor(card.Rarity));
            }
            else
            {
                AddText(cardPanel, "补货中", new Vector2(10, 132), 20, TealDim,
                    HorizontalAlignment.Center, new Vector2(200, 30));
            }
        }

        var refresh = MakeShopButton($"刷新  {SimulationShop.RefreshCost} 代币",
            new Vector2(1050, 310), new Vector2(310, 60), _hub.Tokens >= SimulationShop.RefreshCost);
        refresh.Pressed += TryRefresh;
        _shopOverlay.AddChild(refresh);

        var close = MakeShopButton("关闭", new Vector2(1050, 390), new Vector2(310, 60), true);
        close.Pressed += () =>
        {
            _shopStatus = null;
            _shopOverlay?.QueueFree();
            _shopOverlay = null;
            _shopBackdrop?.QueueFree();
            _shopBackdrop = null;
        };
        _shopOverlay.AddChild(close);

        if (_tokenLabel != null)
        {
            _tokenLabel.Text = $"模拟代币  {_hub.Tokens}";
        }
    }

    private void TryBuyRelic(int slot, RelicModel relic, int price)
    {
        var player = _hub!.Owner!;
        var mod = _hub.Modifier;
        if (mod == null)
        {
            return;
        }
        if (_hub.Tokens < price)
        {
            SetShopStatus("代币不足");
            return;
        }
        SimulationState.AddTokens(player.RunState, player, -price);
        TaskHelper.RunSafely(RelicCmd.Obtain(relic.ToMutable(), player));
        SimulationShop.MarkRelicSold(mod, player, slot);
        ShowShop();
    }

    private void TryBuyCard(int slot, CardModel card, int price)
    {
        var player = _hub!.Owner!;
        var mod = _hub.Modifier;
        if (mod == null)
        {
            return;
        }
        if (_hub.Tokens < price)
        {
            SetShopStatus("代币不足");
            return;
        }
        SimulationState.AddTokens(player.RunState, player, -price);
        TaskHelper.RunSafely(AddCardToDeck(card));
        SimulationShop.MarkCardSold(mod, player, slot);
        ShowShop();
    }

    private static async Task AddCardToDeck(CardModel card)
    {
        await CardPileCmd.Add(card, PileType.Deck);
    }

    private static void IgnoreMouse(Control control)
    {
        control.MouseFilter = MouseFilterEnum.Ignore;
        foreach (var child in control.GetChildren())
        {
            if (child is Control childControl)
            {
                IgnoreMouse(childControl);
            }
        }
    }

    private void TryBuyHeal()
    {
        var player = _hub!.Owner!;
        var mod = _hub.Modifier;
        if (mod == null)
        {
            return;
        }
        if (_hub.Tokens < SimulationShop.HealCost)
        {
            SetShopStatus("代币不足");
            return;
        }
        SimulationState.AddTokens(player.RunState, player, -SimulationShop.HealCost);
        TaskHelper.RunSafely(CreatureCmd.Heal(player.Creature,
            Math.Max(1, player.Creature.MaxHp * 40 / 100)));
        SimulationShop.MarkHealSold(mod, player);
        ShowShop();
    }

    private void TryRefresh()
    {
        var player = _hub!.Owner!;
        var mod = _hub.Modifier;
        if (mod == null)
        {
            return;
        }
        if (_hub.Tokens < SimulationShop.RefreshCost)
        {
            SetShopStatus("代币不足");
            return;
        }
        SimulationState.AddTokens(player.RunState, player, -SimulationShop.RefreshCost);
        SimulationShop.Refresh(mod, player);
        ShowShop();
    }

    private void SetShopStatus(string text)
    {
        if (_shopStatus != null && GodotObject.IsInstanceValid(_shopStatus))
        {
            _shopStatus.Text = text;
        }
    }

    public string DebugBuy(string target)
    {
        if (_shopOverlay == null)
        {
            ShowShop();
        }
        var player = _hub!.Owner!;
        var mod = _hub.Modifier;
        if (mod == null)
        {
            return "no modifier";
        }
        if (target.Equals("heal", StringComparison.OrdinalIgnoreCase))
        {
            TryBuyHeal();
            return "heal bought";
        }
        if (target.StartsWith("card", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(target[4..], out var cardSlot) &&
            cardSlot >= 0 && cardSlot < SimulationShop.CardSlots)
        {
            var card = SimulationShop.ResolveCard(SimulationShop.CardEntry(mod, player, cardSlot));
            if (card == null)
            {
                return "card slot empty";
            }
            var mutable = player.RunState.CreateCard(card, player);
            TryBuyCard(cardSlot, mutable, SimulationShop.CardPriceFor(card.Rarity));
            return $"bought card {cardSlot}";
        }
        if (!int.TryParse(target, out var slot) || slot < 0 || slot >= SimulationShop.RelicSlots)
        {
            return "usage: simbuy <0|1|2|heal|card0-3>";
        }
        var state = SimulationShop.Parse(mod.ShopState);
        var relic = SimulationShop.Resolve(state[slot]);
        if (relic == null)
        {
            return "slot empty";
        }
        TryBuyRelic(slot, relic, SimulationShop.PriceFor(relic.Rarity));
        return $"bought slot {slot}";
    }

    public string DebugRefresh()
    {
        if (_shopOverlay == null)
        {
            ShowShop();
        }
        TryRefresh();
        return "refreshed";
    }

    private static void AttachButtonHover(Control control, float scale = 1.035f, float modulate = 1.08f)
    {
        control.MouseEntered += () => AnimateHover(control, scale, modulate);
        control.MouseExited += () => AnimateHover(control, 1f, 1f);
    }

    private static void AnimateHover(Control control, float scale, float modulate)
    {
        control.PivotOffset = control.Size * 0.5f;
        if (control.HasMeta("hover_tween")
            && control.GetMeta("hover_tween").AsGodotObject() is Tween previous)
        {
            previous.Kill();
        }

        var tween = control.CreateTween();
        tween.SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Quad);
        tween.TweenProperty(control, "scale", Vector2.One * scale, 0.12f);
        tween.Parallel().TweenProperty(control, "modulate",
            new Color(modulate, modulate, modulate), 0.12f);
        control.SetMeta("hover_tween", tween);
    }

    private Button MakeShopButton(string text, Vector2 position, Vector2 size, bool enabled)
    {
        var button = new Button
        {
            Text = text,
            Position = position,
            Size = size,
            Disabled = !enabled
        };
        if (BodyFont != null)
        {
            button.AddThemeFontOverride("font", BodyFont);
        }
        button.AddThemeFontSizeOverride("font_size", 19);
        button.AddThemeStyleboxOverride("normal", TerminalStyle(RaisedBg, TealDim, 1, 3));
        button.AddThemeStyleboxOverride("hover", TerminalStyle(new Color(0.06f, 0.16f, 0.13f, 0.98f), Teal, 2, 3));
        button.AddThemeStyleboxOverride("pressed", TerminalStyle(new Color(0.08f, 0.20f, 0.16f, 0.98f), Teal, 2, 3));
        button.AddThemeStyleboxOverride("disabled", TerminalStyle(new Color(0.02f, 0.05f, 0.045f, 0.9f), new Color(0.12f, 0.22f, 0.19f), 1, 3));
        button.AddThemeColorOverride("font_color", TextSoft);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_disabled_color", new Color(0.38f, 0.48f, 0.44f));
        AttachButtonHover(button);
        return button;
    }

    private static StyleBoxFlat TerminalStyle(Color bg, Color border, int borderWidth, int radius)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 6,
            ContentMarginBottom = 6
        };
    }

    private static void AddBracket(Control parent, Vector2 corner, bool left, bool top)
    {
        var h = new ColorRect
        {
            Position = corner + new Vector2(left ? 0 : -28, top ? 0 : 0),
            Size = new Vector2(28, 2),
            Color = new Color(Teal.R, Teal.G, Teal.B, 0.7f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        var v = new ColorRect
        {
            Position = corner + new Vector2(left ? 0 : -2, top ? 0 : -28),
            Size = new Vector2(2, 28),
            Color = new Color(Teal.R, Teal.G, Teal.B, 0.7f),
            MouseFilter = MouseFilterEnum.Ignore
        };
        h.Name = "Bracket";
        v.Name = "Bracket";
        parent.AddChild(h);
        parent.AddChild(v);
    }

    private Label AddText(Control parent, string text, Vector2 position, int fontSize, Color color,
        HorizontalAlignment align = HorizontalAlignment.Left, Vector2? size = null, Font? font = null)
    {
        var label = new Label
        {
            Text = text,
            Position = position,
            Size = size ?? new Vector2(400, 30),
            HorizontalAlignment = align,
            MouseFilter = MouseFilterEnum.Ignore
        };
        var resolvedFont = font ?? BodyFont;
        if (resolvedFont != null)
        {
            label.AddThemeFontOverride("font", resolvedFont);
        }
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }

    private Label AddLabel(string text, Vector2 position, int fontSize, Font? font = null)
        => AddText(this, text, position, fontSize, TextSoft, HorizontalAlignment.Left, null, font);

    private static ShaderMaterial WhiteMaterial()
    {
        if (_whiteMaterial != null)
        {
            return _whiteMaterial;
        }
        var shader = ResourceLoader.Load<Shader>(
            "res://ArknightsSimulation/shaders/white_silhouette.gdshader");
        _whiteMaterial = new ShaderMaterial { Shader = shader };
        return _whiteMaterial;
    }

    private static ShaderMaterial ScanlineMaterial()
    {
        if (_scanlineMaterial != null)
        {
            return _scanlineMaterial;
        }
        var shader = new Shader
        {
            Code = """
                shader_type canvas_item;
                void fragment() {
                    float a = step(0.55, fract(SCREEN_UV.y * 720.0));
                    COLOR = vec4(0.02, 0.10, 0.08, a * 0.055);
                }
                """
        };
        _scanlineMaterial = new ShaderMaterial { Shader = shader };
        return _scanlineMaterial;
    }

    private Node2D? CreateSilhouette(Node2D source, Node parent, string animation)
    {
        try
        {
            if (source.Duplicate() is not Node2D dup)
            {
                return null;
            }
            if (dup is CanvasItem canvas)
            {
                canvas.Modulate = Colors.White;
            }
            dup.Visible = false;
            parent.AddChild(dup);
            parent.MoveChild(dup, 0);
            dup.Scale *= 1.02f;
            var sprite = new MegaSprite(dup);
            this.RunWhenSpineReady(sprite, state =>
            {
                sprite.SetNormalMaterial(WhiteMaterial());
                state.SetAnimation(animation, true);
            });
            return dup;
        }
        catch (Exception e)
        {
            GD.PushWarning($"[ArknightsSimulation] silhouette failed: {e.Message}");
            return null;
        }
    }

    public void DebugHover(string target)
    {
        if (_closureSilhouette != null)
        {
            _closureSilhouette.Visible = false;
        }
        foreach (var machine in _machines)
        {
            if (machine.Silhouette != null)
            {
                machine.Silhouette.Visible = false;
            }
        }

        if (target.Equals("closure", StringComparison.OrdinalIgnoreCase))
        {
            if (_closureSilhouette != null)
            {
                _closureSilhouette.Visible = true;
            }
            if (_closureHit != null)
            {
                ShowClosureTip(_closureHit);
            }
            return;
        }

        foreach (var machine in _machines)
        {
            if (machine.Title.Contains(target, StringComparison.OrdinalIgnoreCase))
            {
                if (machine.Silhouette != null)
                {
                    machine.Silhouette.Visible = true;
                }
                return;
            }
        }
    }

    public void DebugOpenShop() => ShowShop();
}
