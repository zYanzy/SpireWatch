using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization.Fonts;
using SpireWatch.Shared;

namespace SpireWatch.Mod;

internal sealed class WatchPanel(Window root, string viewerPath)
{
    private readonly CanvasLayer _layer = new() { Name = "SpireWatch", Layer = 100 };
    private readonly ViewerProcess _viewer = new(viewerPath);
    private Button _launcher = null!;
    private Button _roomButton = null!;
    private Control _modalOverlay = null!;
    private ColorRect _backdrop = null!;
    private PanelContainer _panel = null!;
    private Label _countBadgeLabel = null!;
    private RichTextLabel _status = null!;
    private PanelContainer _statusBox = null!;
    private Button _share = null!;
    private Button _stopShare = null!;
    private Button _leave = null!;
    private VBoxContainer _links = null!;
    private Tween? _modalTween;
    private bool _modalOpen;
    private RoomShare? _room;
    private ulong? _watching;
    private ulong _addressRequest;
    private ulong _pendingAddress;
    private ulong _addressDeadline;
    private string? _addressError;

    internal void Mount()
    {
        if (root.HasNode(_layer.Name.ToString()))
        {
            return;
        }

        var theme = StsThemeFactory.CreateBaseTheme();

        // 左上角悬浮入口条（定制 STS2 暗石板 + 古铜金按钮）
        var launchRow = new HBoxContainer
        {
            Position = new Vector2(20, 76),
            Theme = theme,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        launchRow.AddThemeConstantOverride("separation", 8);

        _launcher = StsThemeFactory.CreateButton("浏览器", StsButtonTone.Neutral, fontSize: 15, minSize: new Vector2(88, 36), padX: 14, padY: 6);
        _launcher.TooltipText = "打开尖塔浏览器 (F9)";
        _launcher.Pressed += OpenBrowser;

        _roomButton = StsThemeFactory.CreateButton("共看", StsButtonTone.Neutral, fontSize: 15, minSize: new Vector2(84, 36), padX: 14, padY: 6);
        _roomButton.TooltipText = "打开房间共享网页面板";
        _roomButton.Pressed += TogglePanel;

        launchRow.AddChild(_launcher);
        launchRow.AddChild(_roomButton);
        _layer.AddChild(launchRow);

        BuildModal(theme);
        _layer.AddChild(_modalOverlay);
        root.AddChild(_layer);

        _room = new RoomShare();
        _room.Changed += UpdateRoomView;
        _room.OhSoundReceived += OnOhSoundReceived;
        var timer = new Godot.Timer { WaitTime = 0.25, Autostart = true, ProcessMode = Node.ProcessModeEnum.Always };
        timer.Timeout += Tick;
        _layer.AddChild(timer);
        root.WindowInput += OnWindowInput;
        root.SizeChanged += UpdateModalLayout;
        _layer.TreeExiting += () =>
        {
            _modalTween?.Kill();
            root.WindowInput -= OnWindowInput;
            root.SizeChanged -= UpdateModalLayout;
            _room.OhSoundReceived -= OnOhSoundReceived;
            _room.Changed -= UpdateRoomView;
            _room.Dispose();
            _viewer.Dispose();
        };
        UpdateModalLayout();
        UpdateRoomView();
        ModEntry.Log("Browser entry is ready.");
    }

    private void BuildModal(Theme theme)
    {
        // 全屏 Control + 半透明压暗遮罩（对齐 StsColors.screenBackdrop 与 NModalContainer）
        _modalOverlay = new Control
        {
            Name = "RoomShareModal",
            Theme = theme,
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _modalOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        _backdrop = new ColorRect
        {
            Color = StsColors.screenBackdrop,
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _backdrop.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _backdrop.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                HideModal();
            }
        };
        _modalOverlay.AddChild(_backdrop);

        var center = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _modalOverlay.AddChild(center);

        _panel = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Stop,
        };
        _panel.AddThemeStyleboxOverride("panel", StsThemeFactory.CreatePopupSurfaceStyle());
        _panel.Resized += () => _panel.PivotOffset = _panel.Size * 0.5f;
        center.AddChild(_panel);

        var outer = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        outer.AddThemeConstantOverride("separation", 0);
        _panel.AddChild(outer);

        // 1. 固定顶部标题栏（透明叠加于原版 popup_vertical.tres 手绘框之上，不遮盖原生边角）
        var headerBar = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        headerBar.AddThemeConstantOverride("margin_left", 22);
        headerBar.AddThemeConstantOverride("margin_right", 18);
        headerBar.AddThemeConstantOverride("margin_top", 16);
        headerBar.AddThemeConstantOverride("margin_bottom", 10);
        var headerRow = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        headerRow.AddThemeConstantOverride("separation", 10);

        var title = StsThemeFactory.CreateLabel("房间共享网页", FontType.Bold, 21, StsColors.gold, outlineSize: 4,
            outlineColor: StsColors.cardTitleOutlineRare);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        headerRow.AddChild(title);

        var countBadge = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        countBadge.AddThemeStyleboxOverride("panel", StsThemeFactory.CreateInsetSurfaceStyle(
            new Color(0.86f, 0.90f, 0.96f, 0.92f), 10, 3));
        _countBadgeLabel = StsThemeFactory.CreateLabel("0 个链接", FontType.Bold, 12, StsColors.aqua, outlineSize: 2);
        countBadge.AddChild(_countBadgeLabel);
        headerRow.AddChild(countBadge);

        var closeIcon = StsThemeFactory.TryLoadTexture(StsThemeFactory.CloseIconTexturePath);
        var closeTop = StsThemeFactory.CreateButton(closeIcon is null ? "✕" : "", StsButtonTone.Subtle, fontSize: 14, minSize: new Vector2(36, 36), padX: 6, padY: 4);
        if (closeIcon is not null)
        {
            closeTop.Icon = closeIcon;
            closeTop.ExpandIcon = true;
            closeTop.IconAlignment = HorizontalAlignment.Center;
        }
        closeTop.TooltipText = "关闭 (Esc)";
        closeTop.Pressed += () => HideModal();
        headerRow.AddChild(closeTop);

        headerBar.AddChild(headerRow);
        outer.AddChild(headerBar);
        outer.AddChild(StsThemeFactory.CreateDivider());

        // 2. 中间主体区域（状态条 + ScrollContainer 链接列表）
        var bodyMargin = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        bodyMargin.AddThemeConstantOverride("margin_left", 22);
        bodyMargin.AddThemeConstantOverride("margin_right", 22);
        bodyMargin.AddThemeConstantOverride("margin_top", 12);
        bodyMargin.AddThemeConstantOverride("margin_bottom", 12);
        outer.AddChild(bodyMargin);

        var bodyColumn = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        bodyColumn.AddThemeConstantOverride("separation", 12);
        bodyMargin.AddChild(bodyColumn);

        _statusBox = new PanelContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _statusBox.AddThemeStyleboxOverride("panel", StsThemeFactory.CreateInsetSurfaceStyle(
            new Color(0.84f, 0.88f, 0.94f, 0.90f), 14, 9));
        _status = StsThemeFactory.CreateRichText(14, StsColors.cream);
        _statusBox.AddChild(_status);
        bodyColumn.AddChild(_statusBox);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            FollowFocus = true,
        };
        _links = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _links.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_links);
        bodyColumn.AddChild(scroll);

        // 3. 固定底部操作栏（HFlowContainer 窄屏自动折行防裁切）
        outer.AddChild(StsThemeFactory.CreateDivider());
        var footerBar = new MarginContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        footerBar.AddThemeConstantOverride("margin_left", 20);
        footerBar.AddThemeConstantOverride("margin_right", 20);
        footerBar.AddThemeConstantOverride("margin_top", 12);
        footerBar.AddThemeConstantOverride("margin_bottom", 16);

        var actions = new HFlowContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Alignment = FlowContainer.AlignmentMode.End,
        };
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 8);

        var open = StsThemeFactory.CreateButton("打开浏览器", StsButtonTone.Neutral, fontSize: 14, minSize: new Vector2(102, 36));
        open.Pressed += OpenBrowser;
        actions.AddChild(open);

        _share = StsThemeFactory.CreateButton("共享当前网页", StsButtonTone.Primary, fontSize: 14, minSize: new Vector2(116, 36));
        _share.Pressed += ShareCurrentPage;
        actions.AddChild(_share);

        _stopShare = StsThemeFactory.CreateButton("撤回我的链接", StsButtonTone.Danger, fontSize: 14, minSize: new Vector2(116, 36));
        _stopShare.Pressed += () => _room?.Share(null, Time.GetTicksMsec());
        actions.AddChild(_stopShare);

        _leave = StsThemeFactory.CreateButton("退出共看", StsButtonTone.Danger, fontSize: 14, minSize: new Vector2(92, 36));
        _leave.Pressed += LeaveSharedViewer;
        actions.AddChild(_leave);

        var closeBottom = StsThemeFactory.CreateButton("关闭", StsButtonTone.Subtle, fontSize: 14, minSize: new Vector2(72, 36));
        closeBottom.Pressed += () => HideModal();
        actions.AddChild(closeBottom);

        footerBar.AddChild(actions);
        outer.AddChild(footerBar);
    }

    private void UpdateModalLayout()
    {
        if (!GodotObject.IsInstanceValid(_panel))
        {
            return;
        }
        var viewportSize = root.GetVisibleRect().Size;
        if (viewportSize.X <= 0 || viewportSize.Y <= 0)
        {
            viewportSize = new Vector2(1280, 720);
        }
        var width = Mathf.Clamp(viewportSize.X - 64f, 360f, 560f);
        var height = Mathf.Clamp(viewportSize.Y - 88f, 280f, 520f);
        _panel.CustomMinimumSize = new Vector2(width, height);
        _panel.PivotOffset = new Vector2(width * 0.5f, height * 0.5f);
    }

    private void ShowModal()
    {
        if (_modalOpen && _modalOverlay.Visible)
        {
            UpdateRoomView();
            return;
        }
        _modalOpen = true;
        UpdateModalLayout();
        UpdateRoomView();

        _modalTween?.Kill();
        _modalOverlay.Visible = true;
        _backdrop.Color = new Color(StsColors.screenBackdrop.R, StsColors.screenBackdrop.G, StsColors.screenBackdrop.B, 0f);
        _panel.Modulate = new Color(1f, 1f, 1f, 0f);
        _panel.Scale = new Vector2(0.94f, 0.94f);
        _panel.PivotOffset = _panel.CustomMinimumSize * 0.5f;

        _modalTween = _modalOverlay.CreateTween().SetParallel();
        _modalTween.TweenProperty(_backdrop, "color:a", StsColors.screenBackdrop.A, 0.18f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        _modalTween.TweenProperty(_panel, "modulate:a", 1f, 0.18f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);
        _modalTween.TweenProperty(_panel, "scale", Vector2.One, 0.2f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Back);
    }

    private void HideModal(bool immediate = false)
    {
        if (!_modalOpen && !_modalOverlay.Visible)
        {
            return;
        }
        _modalOpen = false;
        _modalTween?.Kill();
        if (immediate || !_modalOverlay.IsInsideTree())
        {
            _modalOverlay.Visible = false;
            return;
        }
        _modalTween = _modalOverlay.CreateTween().SetParallel();
        _modalTween.TweenProperty(_backdrop, "color:a", 0f, 0.12f)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Cubic);
        _modalTween.TweenProperty(_panel, "modulate:a", 0f, 0.12f)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Cubic);
        _modalTween.TweenProperty(_panel, "scale", new Vector2(0.95f, 0.95f), 0.12f)
            .SetEase(Tween.EaseType.In)
            .SetTrans(Tween.TransitionType.Cubic);
        _modalTween.Chain().TweenCallback(Callable.From(() =>
        {
            if (!_modalOpen && GodotObject.IsInstanceValid(_modalOverlay))
            {
                _modalOverlay.Visible = false;
            }
        }));
    }

    private void OnWindowInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F9 })
        {
            root.SetInputAsHandled();
            OpenBrowser();
        }
        else if (_modalOpen && input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape })
        {
            root.SetInputAsHandled();
            HideModal();
        }
    }

    private void TogglePanel()
    {
        if (_modalOpen)
        {
            HideModal();
        }
        else
        {
            ShowModal();
        }
    }

    private void OpenBrowser()
    {
        if (_viewer.Show())
        {
            HideModal();
        }
        else
        {
            _addressError = "浏览器启动失败，请检查安装文件。";
            ShowModal();
        }
    }

    private void ShareCurrentPage()
    {
        if (_room is not { IsInRoom: true, HasRoomState: true, IsChangingShare: false } ||
            _pendingAddress != 0)
        {
            return;
        }
        _addressError = null;
        var request = ++_addressRequest;
        if (_viewer.RequestAddress(request))
        {
            _pendingAddress = request;
            _addressDeadline = Time.GetTicksMsec() + 2_000;
        }
        else
        {
            _addressError = "请先打开浏览器并加载要共享的网页。";
        }
        UpdateRoomView();
    }

    private void Tick()
    {
        var now = Time.GetTicksMsec();
        _room?.Update(now);
        while (_viewer.TryReadOhPlayed(out var clipIndex))
        {
            _room?.SendOhSound(clipIndex);
        }
        while (_viewer.TryReadAddress(out var reply))
        {
            if (_pendingAddress == 0 || reply.Request != _pendingAddress)
            {
                continue;
            }
            _pendingAddress = 0;
            if (!SharedAddress.IsValid(reply.Address))
            {
                _addressError = "请先加载有效的 HTTP 或 HTTPS 网页。";
            }
            else
            {
                _room?.Share(reply.Address, now);
                _addressError = null;
            }
            UpdateRoomView();
        }
        if (_pendingAddress != 0 && now >= _addressDeadline)
        {
            _pendingAddress = 0;
            _addressError = "未能读取当前网址，请重试。";
            UpdateRoomView();
        }
        if (_watching is not null && !_viewer.IsRunning)
        {
            _watching = null;
            UpdateRoomView();
        }
    }

    private void OpenSharedPage(SharedPage page)
    {
        _addressError = null;
        if (_viewer.Show(page.Address))
        {
            _watching = page.Owner;
            HideModal();
        }
        else
        {
            _addressError = "浏览器启动失败，请检查安装文件。";
        }
        UpdateRoomView();
    }

    private void OnOhSoundReceived(int clipIndex) => _viewer.PlayOh(clipIndex);

    private void LeaveSharedViewer()
    {
        _watching = null;
        _viewer.StopShared();
        UpdateRoomView();
    }

    private void UpdateRoomView()
    {
        var room = _room;
        var inRoom = room?.IsInRoom == true;
        var pages = room?.Pages ?? [];
        if (_watching is { } owner && (!inRoom || !pages.Any(page => page.Owner == owner)))
        {
            _watching = null;
            _viewer.StopShared();
        }
        if (!inRoom && _addressError is null)
        {
            _pendingAddress = 0;
            HideModal(immediate: true);
        }
        _share.Visible = inRoom;
        _share.Disabled = _pendingAddress != 0 || room is not { HasRoomState: true, IsChangingShare: false };
        _stopShare.Visible = inRoom && pages.Any(page => page.Owner == room!.LocalPlayer);
        _stopShare.Disabled = _share.Disabled;
        _leave.Visible = _watching is not null;
        _roomButton.Visible = inRoom;
        _roomButton.Text = pages.Count > 0 ? $"共看 · {pages.Count}" : "共看";
        StsThemeFactory.ApplyButtonStyle(_roomButton, pages.Count > 0 ? StsButtonTone.Primary : StsButtonTone.Neutral, fontSize: 15, padX: 14, padY: 6);

        _countBadgeLabel.Text = inRoom ? $"{pages.Count} 个链接" : "未联机";
        _countBadgeLabel.AddThemeColorOverride("font_color", pages.Count > 0 ? StsColors.aqua : StsColors.cream);

        UpdateStatusBanner(room, pages.Count);
        RebuildLinkList(room, pages);
    }

    private void UpdateStatusBanner(RoomShare? room, int pageCount)
    {
        string text;
        Color accentBorder;
        if (_addressError is not null)
        {
            text = $"[b][color=#FF5555]提示：[/color][/b][color=#FFF6E2]{StsThemeFactory.EscapeBbcode(_addressError)}[/color]";
            accentBorder = StsColors.red;
        }
        else if (room is { IsChangingShare: true })
        {
            text = "[color=#87CEEB]正在同步共享状态…[/color]";
            accentBorder = StsColors.blue;
        }
        else if (room is { RequestTimedOut: true })
        {
            text = "[b][color=#FF5555]同步超时：[/color][/b][color=#FFF6E2]未收到房间确认，可重试。[/color]";
            accentBorder = StsColors.red;
        }
        else if (room is { IsInRoom: true, HasRoomState: false })
        {
            text = "[color=#87CEEB]等待房间同步，请确认房主已更新 Mod。[/color]";
            accentBorder = StsColors.blue;
        }
        else if (room is { IsInRoom: true })
        {
            text = pageCount > 0
                ? $"[color=#2AEBBE]房间内共有 [b]{pageCount}[/b] 条共享网页[/color][color=#FFF6E2]，点击下方条目即可打开共看。[/color]"
                : "[color=#FFF6E2]当前没有共享网页。打开浏览器后点下方 [b][color=#EFC851]共享当前网页[/color][/b] 即可分享。[/color]";
            accentBorder = pageCount > 0 ? StsColors.aqua : StsThemeFactory.BronzeBorderMuted;
        }
        else
        {
            text = "[color=#FFF6E2]进入合作房间后可与队友共享直播或网页。[/color]";
            accentBorder = StsThemeFactory.BronzeBorderMuted;
        }

        _status.Text = text;
        _statusBox.AddThemeStyleboxOverride("panel", StsThemeFactory.CreateInsetSurfaceStyle(
            accentBorder == StsColors.red
                ? new Color(1.05f, 0.78f, 0.78f, 0.94f)
                : accentBorder == StsColors.aqua
                    ? new Color(0.80f, 1.02f, 0.98f, 0.94f)
                    : new Color(0.84f, 0.88f, 0.94f, 0.90f),
            14, 9));
    }

    private void RebuildLinkList(RoomShare? room, IReadOnlyList<SharedPage> pages)
    {
        foreach (var child in _links.GetChildren())
        {
            _links.RemoveChild(child);
            child.QueueFree();
        }

        if (pages.Count == 0)
        {
            var emptyCard = new PanelContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            emptyCard.AddThemeStyleboxOverride("panel", StsThemeFactory.CreateInsetSurfaceStyle(
                new Color(0.82f, 0.86f, 0.92f, 0.86f), 16, 22));
            var emptyText = StsThemeFactory.CreateRichText(14, StsColors.halfTransparentCream);
            emptyText.Text = "[center][b][color=#EFC851]暂无共享网页[/color][/b]\n[color=#FFF6E2B8]点击下方「打开浏览器」或按 F9 加载直播间后即可分享给队友[/color][/center]";
            emptyCard.AddChild(emptyText);
            _links.AddChild(emptyCard);
            return;
        }

        foreach (var page in pages)
        {
            _links.AddChild(CreateSharedPageCard(room!, page));
        }
    }

    private Control CreateSharedPageCard(RoomShare room, SharedPage page)
    {
        var address = new Uri(page.Address);
        var isWatching = _watching == page.Owner;
        var isLocal = page.Owner == room.LocalPlayer;
        var playerName = StsThemeFactory.EscapeBbcode(room.GetPlayerName(page.Owner));
        var hostText = StsThemeFactory.EscapeBbcode(address.IdnHost);
        var (siteIcon, siteBorder, siteColor, siteFill) = GetSiteBadge(address);

        var card = StsThemeFactory.CreateButton("", StsButtonTone.Card, fontSize: 14, minSize: new Vector2(0, 62), padX: 14, padY: 10, animateScale: false);
        card.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        card.TooltipText = page.Address;
        if (isWatching)
        {
            StsThemeFactory.ApplyButtonStyle(card, StsButtonTone.Card, fontSize: 14, padX: 14, padY: 10,
                normalTintOverride: new Color(0.82f, 1.12f, 1.08f, 1f));
        }
        StsThemeFactory.AttachButtonMotion(card, hoverScale: 1.015f, pressScale: 0.985f);
        card.Pressed += () => OpenSharedPage(page);

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        row.AddThemeConstantOverride("separation", 12);
        var margin = new MarginContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 12);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 8);
        margin.AddThemeConstantOverride("margin_bottom", 8);
        margin.AddChild(row);
        card.AddChild(margin);

        var iconBadge = new PanelContainer
        {
            CustomMinimumSize = new Vector2(36, 36),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        iconBadge.AddThemeStyleboxOverride("panel", StsThemeFactory.CreateFlatBox(siteFill, siteBorder, 1, 7, 4, 2));
        var iconLabel = StsThemeFactory.CreateLabel(siteIcon, FontType.Bold, 15, siteColor, outlineSize: 2);
        iconLabel.HorizontalAlignment = HorizontalAlignment.Center;
        iconBadge.AddChild(iconLabel);
        row.AddChild(iconBadge);

        var info = StsThemeFactory.CreateRichText(14, StsColors.cream);
        info.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        var tags = "";
        if (isLocal)
        {
            tags += " [color=#87CEEB](我)[/color]";
        }
        if (isWatching)
        {
            tags += " [b][color=#2AEBBE]· 共看中[/color][/b]";
        }
        info.Text = $"[b][color=#EFC851]{playerName}[/color][/b]{tags}\n[color=#FFF6E2CC]{hostText}[/color]";
        row.AddChild(info);

        var actionHint = StsThemeFactory.CreateLabel(isWatching ? "查看中" : "打开 ›", FontType.Bold, 13,
            isWatching ? StsColors.aqua : StsColors.gold, outlineSize: 2);
        actionHint.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(actionHint);

        return card;
    }

    private static (string Glyph, Color Border, Color Text, Color Fill) GetSiteBadge(Uri address)
    {
        if (address.Host.Contains("douyu.com", StringComparison.OrdinalIgnoreCase))
        {
            return ("斗", StsColors.orange, StsColors.gold, new Color("#3A2512E8"));
        }
        if (address.Host.Contains("bilibili.com", StringComparison.OrdinalIgnoreCase))
        {
            return ("B", StsColors.blue, StsColors.aqua, new Color("#132D3BE8"));
        }
        return ("网", StsThemeFactory.BronzeBorder, StsColors.cream, new Color("#252B36E8"));
    }
}
