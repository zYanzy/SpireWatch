using Godot;
using SpireWatch.Shared;

namespace SpireWatch.Mod;

internal sealed class WatchPanel(Window root, string viewerPath)
{
    private readonly CanvasLayer _layer = new() { Name = "SpireWatch", Layer = 100 };
    private readonly Button _launcher = new() { Text = "浏览器", FocusMode = Control.FocusModeEnum.None };
    private readonly Button _roomButton = new() { Text = "共看", FocusMode = Control.FocusModeEnum.None };
    private readonly PanelContainer _panel = new() { MouseFilter = Control.MouseFilterEnum.Stop };
    private readonly Label _status = new();
    private readonly Button _share = new() { Text = "共享当前网页", FocusMode = Control.FocusModeEnum.None };
    private readonly Button _stopShare = new() { Text = "撤回我的链接", FocusMode = Control.FocusModeEnum.None };
    private readonly Button _leave = new() { Text = "退出共看", FocusMode = Control.FocusModeEnum.None };
    private readonly VBoxContainer _links = new();
    private readonly ViewerProcess _viewer = new(viewerPath);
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

        var theme = new Theme
        {
            DefaultFont = new SystemFont { FontNames = ["Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI"] },
        };
        var launchRow = new HBoxContainer { Position = new(20, 76), Theme = theme };
        launchRow.AddThemeConstantOverride("separation", 5);
        _launcher.CustomMinimumSize = new(82, 33);
        _launcher.Pressed += OpenBrowser;
        _roomButton.Pressed += TogglePanel;
        launchRow.AddChild(_launcher);
        launchRow.AddChild(_roomButton);
        _layer.AddChild(launchRow);

        var background = new StyleBoxFlat
        {
            BgColor = new Color("#211d24"),
            BorderColor = new Color("#8c725e"),
            BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1,
            ContentMarginBottom = 10, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 10,
        };
        _panel.Position = new(20, 116);
        _panel.CustomMinimumSize = new(330, 100);
        _panel.Theme = theme;
        _panel.AddThemeStyleboxOverride("panel", background);
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 7);
        column.AddChild(new Label { Text = "房间共享网页" });
        column.AddChild(_status);

        var row = new HBoxContainer();
        var open = new Button { Text = "打开浏览器", FocusMode = Control.FocusModeEnum.None };
        open.Pressed += OpenBrowser;
        row.AddChild(open);
        _share.Pressed += ShareCurrentPage;
        row.AddChild(_share);
        _stopShare.Pressed += () => _room?.Share(null, Time.GetTicksMsec());
        row.AddChild(_stopShare);
        _leave.Pressed += LeaveSharedViewer;
        row.AddChild(_leave);
        column.AddChild(row);
        column.AddChild(_links);
        _panel.AddChild(column);
        _panel.Hide();
        _layer.AddChild(_panel);
        root.AddChild(_layer);

        _room = new RoomShare();
        _room.Changed += UpdateRoomView;
        var timer = new Godot.Timer { WaitTime = 0.25, Autostart = true, ProcessMode = Node.ProcessModeEnum.Always };
        timer.Timeout += Tick;
        _layer.AddChild(timer);
        root.WindowInput += OnWindowInput;
        _layer.TreeExiting += () =>
        {
            root.WindowInput -= OnWindowInput;
            _room.Changed -= UpdateRoomView;
            _room.Dispose();
            _viewer.Dispose();
        };
        UpdateRoomView();
        ModEntry.Log("Browser entry is ready.");
    }

    private void OnWindowInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.F9 })
        {
            root.SetInputAsHandled();
            OpenBrowser();
        }
    }

    private void TogglePanel()
    {
        _panel.Visible = !_panel.Visible;
        if (_panel.Visible)
        {
            UpdateRoomView();
        }
    }

    private void OpenBrowser()
    {
        if (_viewer.Show())
        {
            _panel.Hide();
        }
        else
        {
            _status.Text = "浏览器启动失败，请检查安装文件。";
            _panel.Show();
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
            _panel.Hide();
        }
        else
        {
            _addressError = "浏览器启动失败，请检查安装文件。";
        }
        UpdateRoomView();
    }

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
        if (!inRoom)
        {
            _pendingAddress = 0;
            _addressError = null;
            _panel.Hide();
        }
        _share.Visible = inRoom;
        _share.Disabled = _pendingAddress != 0 || room is not { HasRoomState: true, IsChangingShare: false };
        _stopShare.Visible = inRoom && pages.Any(page => page.Owner == room!.LocalPlayer);
        _stopShare.Disabled = _share.Disabled;
        _leave.Visible = _watching is not null;
        _roomButton.Visible = inRoom;
        _roomButton.Text = pages.Count > 0 ? $"共看 · {pages.Count}" : "共看";
        _status.Text = _addressError ?? (room switch
        {
            { IsChangingShare: true } => "正在同步共享状态…",
            { RequestTimedOut: true } => "未收到房间确认，可重试。",
            { IsInRoom: true, HasRoomState: false } => "等待房间同步，请确认房主已更新 Mod。",
            { IsInRoom: true } => pages.Count > 0 ? "选择要打开的网页。" : "当前没有共享网页。",
            _ => "进入合作房间后可共享直播。",
        });

        foreach (var child in _links.GetChildren())
        {
            _links.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var page in pages)
        {
            var address = new Uri(page.Address);
            var label = $"{room!.GetPlayerName(page.Owner)} · {address.IdnHost}";
            var button = new Button
            {
                Text = label,
                TooltipText = page.Address,
                Alignment = HorizontalAlignment.Left,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                FocusMode = Control.FocusModeEnum.None,
            };
            button.Pressed += () => OpenSharedPage(page);
            _links.AddChild(button);
        }
    }
}
