using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SpireWatch.Shared;

namespace SpireWatch.Viewer;

internal sealed class ViewerWindow : Form
{
    private const int TitleBarHeight = 32;
    private const int CompactHeight = 40;
    private const int FrameSide = 12;
    private const int FrameTop = 10;
    private const int FrameBottom = 12;
    private const int ResizeGrip = 12;

    private readonly Process? _game;
    private readonly bool _integrated;
    private readonly string _profile;
    private readonly string _logPath;
    private readonly bool _diagnostics = Environment.GetEnvironmentVariable("SPIREWATCH_DIAGNOSTICS") == "1";
    private readonly Font _titleFont = new("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
    private readonly Font _buttonFont = new("Microsoft YaHei UI", 9f, FontStyle.Bold);
    private readonly Font _regularFont = new("Microsoft YaHei UI", 9f, FontStyle.Regular);
    private readonly WebView2 _view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = SlateChrome.SlateMid };
    private readonly TextBox _address = new() { Dock = DockStyle.Fill, PlaceholderText = "输入网址或搜索关键词" };
    private readonly SlatePanel _addressFrame;
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 26, Padding = new Padding(10, 0, 10, 0), TextAlign = ContentAlignment.MiddleLeft, Visible = false };
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 350 };
    private readonly System.Windows.Forms.Timer _ohResetTimer = new() { Interval = OhSoundSequence.ClimaxDurationMs };
    private readonly SlateLayoutPanel _titleBar;
    private readonly SlateLayoutPanel _toolbar;
    private readonly SlateLayoutPanel _sideBar;
    private readonly SlateButton _maximizeButton;
    private readonly SlateButton _back;
    private readonly SlateButton _forward;
    private readonly SlateButton _liveRoom;
    private readonly SlateButton _ohButton;
    private readonly ContextMenuStrip _liveRoomMenu = new();
    private readonly OhSoundSequence _ohSequence = new();
    private readonly OhSoundPlayer _ohPlayer = new();
    private StreamWriter? _output;
    private ulong _ohClimaxGeneration;
    private Uri _target = AddressInput.LiveRoom;
    private string? _pendingSharedNavigation;
    private Rectangle? _restoreBounds;
    private Rectangle? _maximizedRestoreBounds;
    private bool _addressFocused;
    private bool _requestedVisible;
    private bool _positioned;
    private bool _followingRoom;
    private bool _initializing;
    private bool _sampling;
    private int _timerTicks;
    private int _navigationSequence;

    internal ViewerWindow(int? gameProcessId, string profile)
    {
        _integrated = gameProcessId.HasValue;
        _game = _integrated ? Process.GetProcessById(gameProcessId!.Value) : null;
        _profile = profile;
        _logPath = Path.Combine(profile, $"viewer-{Environment.ProcessId}.log");
        Text = "尖塔浏览器";
        StartPosition = _integrated ? FormStartPosition.Manual : FormStartPosition.CenterScreen;
        ClientSize = new Size(1072, 688);
        MinimumSize = new Size(520, 360);
        FormBorderStyle = FormBorderStyle.None;
        Padding = new Padding(FrameSide, FrameTop, FrameSide, FrameBottom);
        BackColor = SlateChrome.SlateMid;
        DoubleBuffered = true;
        ResizeRedraw = true;
        ShowInTaskbar = !_integrated;
        TopMost = _integrated;

        // 顶部标题栏直接融入整块深石板底板，无分割硬框
        _titleBar = new SlateLayoutPanel(this)
        {
            Dock = DockStyle.Top,
            Height = TitleBarHeight,
            ColumnCount = 5,
            Padding = new Padding(6, 0, 2, 2),
        };
        _titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        _titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));
        _titleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34));

        var titleLabel = new Label
        {
            Text = "◆  尖塔浏览器",
            Font = _titleFont,
            ForeColor = SlateChrome.Gold,
            BackColor = Color.Transparent,
            AutoSize = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        var hotkeyHint = new Label
        {
            Text = _integrated ? "F9 收起/呼出" : "",
            Font = _regularFont,
            ForeColor = SlateChrome.MutedText,
            BackColor = Color.Transparent,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 1, 0, 0),
        };
        AttachTitleBarDrag(_titleBar);
        AttachTitleBarDrag(titleLabel);
        AttachTitleBarDrag(hotkeyHint);
        _titleBar.Controls.Add(titleLabel, 0, 0);
        _titleBar.Controls.Add(hotkeyHint, 1, 0);

        var minButton = CreateChromeButton("—", "收起浏览器", isDanger: false, HideViewer);
        _maximizeButton = CreateChromeButton("□", "最大化或还原", isDanger: false, ToggleMaximize);
        var closeButton = CreateChromeButton("✕", "关闭浏览器", isDanger: true, Close);
        _titleBar.Controls.Add(minButton, 2, 0);
        _titleBar.Controls.Add(_maximizeButton, 3, 0);
        _titleBar.Controls.Add(closeButton, 4, 0);

        _toolbar = new SlateLayoutPanel(this)
        {
            Dock = DockStyle.Top,
            Height = CompactHeight,
            ColumnCount = 7,
            Padding = new Padding(0, 0, 0, 4),
        };
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 36));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));

        _back = AddButton("‹", "后退", 0, () =>
        {
            _followingRoom = false;
            _view.CoreWebView2?.GoBack();
        });
        _forward = AddButton("›", "前进", 1, () =>
        {
            _followingRoom = false;
            _view.CoreWebView2?.GoForward();
        });
        AddButton("↻", "刷新", 2, () =>
        {
            if (_view.CoreWebView2 is { } web)
            {
                _pendingSharedNavigation = _followingRoom ? web.Source : null;
                web.Reload();
            }
            else
            {
                _ = InitializeAsync();
            }
        });
        _liveRoom = AddButton("6657 ▾", "切换直播间", 3, ShowLiveRoomMenu, isPrimary: true);
        InitializeLiveRoomMenu();
        UpdateLiveRoomSwitcher(_target);

        _addressFrame = new SlatePanel(this)
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 6, 10, 4),
            Margin = new Padding(4, 3, 4, 3),
        };
        _address.BackColor = SlateChrome.SlateRecessed;
        _address.ForeColor = SlateChrome.Cream;
        _address.Font = _regularFont;
        _address.BorderStyle = BorderStyle.None;
        _address.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SubmitAddress();
            }
        };
        _address.Enter += (_, _) =>
        {
            _addressFocused = true;
            _address.BackColor = SlateChrome.SlateRecessedFocus;
            _addressFrame.Invalidate();
        };
        _address.Leave += (_, _) =>
        {
            _addressFocused = false;
            _address.BackColor = SlateChrome.SlateRecessed;
            _addressFrame.Invalidate();
        };
        _addressFrame.Controls.Add(_address);
        _addressFrame.Paint += (_, e) => PaintAddressTrough(e.Graphics);
        _toolbar.Controls.Add(_addressFrame, 4, 0);

        AddButton("前往", "前往地址或搜索", 5, SubmitAddress);
        AddButton("收起", "收起浏览器", 6, HideViewer);

        _sideBar = new SlateLayoutPanel(this)
        {
            Dock = DockStyle.Right,
            Width = 44,
            ColumnCount = 1,
            RowCount = 1,
            Padding = new Padding(4, 0, 0, 0),
        };
        _sideBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _sideBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _ohButton = new SlateButton(this, SlateButtonKind.Standard)
        {
            Text = _ohSequence.ButtonLabel,
            AccessibleName = "哦声按钮",
            Font = _buttonFont,
            Size = new Size(34, 34),
            Anchor = AnchorStyles.None,
        };
        _ohButton.Click += (_, _) => TriggerLocalOh();
        _sideBar.Controls.Add(_ohButton, 0, 0);

        _status.BackColor = SlateChrome.SlateRecessed;
        _status.ForeColor = SlateChrome.Cream;
        _status.Font = _regularFont;

        Controls.Add(_view);
        Controls.Add(_sideBar);
        Controls.Add(_status);
        Controls.Add(_toolbar);
        Controls.Add(_titleBar);
        _tick.Tick += (_, _) => Tick();
        _ohResetTimer.Tick += (_, _) =>
        {
            _ohResetTimer.Stop();
            if (_ohSequence.CompleteClimax(_ohClimaxGeneration))
            {
                _ohButton.Text = _ohSequence.ButtonLabel;
            }
        };
        UpdateWindowRegion();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            const int CsDropShadow = 0x00020000;
            var cp = base.CreateParams;
            cp.ClassStyle |= CsDropShadow;
            return cp;
        }
    }

    protected override bool ShowWithoutActivation => _integrated;

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateWindowRegion();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (_restoreBounds is not null)
        {
            base.OnPaintBackground(e);
            return;
        }
        SlateChrome.PaintSlateBackdrop(e.Graphics, this, this);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_restoreBounds is not null || _maximizedRestoreBounds is not null)
        {
            return;
        }
        SlateChrome.PaintSlabEdgeDepth(e.Graphics, ClientSize.Width, ClientSize.Height);
    }

    protected override void WndProc(ref Message m)
    {
        const int WmNcHitTest = 0x0084;
        const int HtLeft = 10;
        const int HtRight = 11;
        const int HtTop = 12;
        const int HtTopLeft = 13;
        const int HtTopRight = 14;
        const int HtBottom = 15;
        const int HtBottomLeft = 16;
        const int HtBottomRight = 17;

        base.WndProc(ref m);
        if (m.Msg != WmNcHitTest || _restoreBounds is not null || _maximizedRestoreBounds is not null)
        {
            return;
        }
        var raw = m.LParam.ToInt64();
        var screenPoint = new Point(unchecked((short)(raw & 0xFFFF)), unchecked((short)((raw >> 16) & 0xFFFF)));
        var p = PointToClient(screenPoint);
        var left = p.X < ResizeGrip;
        var right = p.X >= ClientSize.Width - ResizeGrip;
        var top = p.Y < ResizeGrip;
        var bottom = p.Y >= ClientSize.Height - ResizeGrip;

        if (top && left) m.Result = HtTopLeft;
        else if (top && right) m.Result = HtTopRight;
        else if (bottom && left) m.Result = HtBottomLeft;
        else if (bottom && right) m.Result = HtBottomRight;
        else if (left) m.Result = HtLeft;
        else if (right) m.Result = HtRight;
        else if (top) m.Result = HtTop;
        else if (bottom) m.Result = HtBottom;
    }

    private void UpdateWindowRegion()
    {
        if (IsDisposed)
        {
            return;
        }
        var previous = Region;
        if (_restoreBounds is not null || _maximizedRestoreBounds is not null || Width <= 40 || Height <= 40)
        {
            Region = null;
        }
        else
        {
            using var path = SlateChrome.BuildSlabPath(Width, Height);
            Region = new Region(path);
        }
        previous?.Dispose();
    }

    private void PaintAddressTrough(Graphics g)
    {
        var rect = new Rectangle(0, 0, _addressFrame.Width, _addressFrame.Height);
        var texture = _addressFocused ? SlateChrome.TroughFocus : SlateChrome.TroughNormal;
        if (texture is not null)
        {
            SlateChrome.DrawNineSlice(g, texture, rect, marginX: 12, marginY: 10);
            return;
        }

        var fallbackRect = new Rectangle(1, 1, Math.Max(4, _addressFrame.Width - 3), Math.Max(4, _addressFrame.Height - 3));
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = SlateChrome.BuildChamferedRect(fallbackRect, chamfer: 4.5f);
        using var fill = new SolidBrush(_addressFocused ? SlateChrome.SlateRecessedFocus : SlateChrome.SlateRecessed);
        g.FillPath(fill, path);
    }

    internal void Start()
    {
        _ = Handle;
        _tick.Start();
        BeginInvoke(() =>
        {
            if (_integrated)
            {
                _ = ListenAsync();
            }
            else
            {
                ShowViewer();
            }
        });
    }

    private async Task ListenAsync()
    {
        try
        {
            using var input = new StreamReader(Console.OpenStandardInput());
            using var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            _output = output;
            while (await input.ReadLineAsync() is { } command)
            {
                switch (command)
                {
                    case "show":
                        ShowViewer();
                        break;
                    case var watch when watch.StartsWith("watch-page ", StringComparison.Ordinal) &&
                        SharedAddress.IsValid(watch[11..]):
                        Navigate(new Uri(watch[11..]), shared: true);
                        ShowViewer();
                        break;
                    case var request when request.StartsWith("get-page ", StringComparison.Ordinal) &&
                        ulong.TryParse(request.AsSpan(9), NumberStyles.None, CultureInfo.InvariantCulture, out var number):
                        var source = _view.CoreWebView2?.Source;
                        var address = Uri.TryCreate(source, UriKind.Absolute, out var page)
                            ? SharedAddress.FromPage(page) : null;
                        var response = SharedAddress.IsValid(address) ? address : "";
                        WriteOutput($"page {number.ToString(CultureInfo.InvariantCulture)} {response}");
                        break;
                    case var oh when oh.StartsWith("play-oh ", StringComparison.Ordinal) &&
                        int.TryParse(oh.AsSpan(8), NumberStyles.None, CultureInfo.InvariantCulture, out var clipIndex):
                        PlayRemoteOh(clipIndex);
                        break;
                    case "stop-room" when _followingRoom:
                        Log("Stopped shared viewer.");
                        Close();
                        return;
                    case "close":
                        Close();
                        return;
                }
            }
        }
        catch (IOException exception)
        {
            Log($"Viewer command stream closed: {exception.Message}");
        }
        finally
        {
            _output = null;
        }
        if (!IsDisposed)
        {
            Close();
        }
    }

    private void Tick()
    {
        if (_game is not null)
        {
            if (_game.HasExited)
            {
                Close();
                return;
            }
            ApplyVisibility();
        }
        if (_diagnostics && _requestedVisible && !_sampling && ++_timerTicks % 24 == 0 && _view.CoreWebView2 is not null)
        {
            _ = SampleMediaAsync();
        }
    }

    private void ShowViewer()
    {
        _requestedVisible = true;
        if (_integrated)
        {
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            ApplyVisibility();
        }
        else
        {
            Show();
            WindowState = FormWindowState.Normal;
        }
        _ = InitializeAsync();
    }

    private void HideViewer()
    {
        _requestedVisible = false;
        if (_game is null)
        {
            WindowState = FormWindowState.Minimized;
            return;
        }
        var gameWindow = GetGameHandle();
        if (gameWindow != 0 && GameWindow.GetForegroundWindow() == Handle)
        {
            GameWindow.SetForegroundWindow(gameWindow);
        }
        Hide();
        Log("Viewer hidden.");
    }

    private void ApplyVisibility()
    {
        var gameWindow = GetGameHandle();
        var foreground = GameWindow.GetForegroundWindow();
        var show = _requestedVisible && gameWindow != 0 && !GameWindow.IsIconic(gameWindow) &&
            (foreground == gameWindow || foreground == Handle || (_liveRoomMenu.Visible && foreground == _liveRoomMenu.Handle));
        if (Visible == show)
        {
            return;
        }
        if (!show)
        {
            Hide();
            return;
        }
        if (!_positioned)
        {
            var gameBounds = GameWindow.ClientBounds(gameWindow);
            if (!gameBounds.IsEmpty)
            {
                var workArea = Screen.FromHandle(gameWindow).WorkingArea;
                var width = Math.Min(1080, Math.Min(workArea.Width, Math.Max(500, gameBounds.Width - 40)));
                var height = Math.Min(710, Math.Min(workArea.Height, Math.Max(340, gameBounds.Height - 70)));
                var left = Math.Clamp(gameBounds.Left + 20, workArea.Left, workArea.Right - width);
                var top = Math.Clamp(gameBounds.Top + 48, workArea.Top, workArea.Bottom - height);
                Bounds = new Rectangle(left, top, width, height);
                _positioned = true;
            }
        }
        Show();
        Log("Viewer shown beside game.");
    }

    private nint GetGameHandle()
    {
        if (_game is null)
        {
            return 0;
        }
        _game.Refresh();
        return _game.MainWindowHandle;
    }

    private async Task InitializeAsync()
    {
        if (_initializing || _view.CoreWebView2 is not null)
        {
            return;
        }
        _initializing = true;
        try
        {
            var environment = await CoreWebView2Environment.CreateAsync(
                userDataFolder: Path.Combine(_profile, "WebView2"));
            await _view.EnsureCoreWebView2Async(environment);
            if (IsDisposed || _view.CoreWebView2 is not { } web)
            {
                return;
            }
            web.Settings.AreHostObjectsAllowed = false;
            web.Settings.IsWebMessageEnabled = false;
            web.NavigationStarting += (_, e) =>
            {
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var destination) || !AddressInput.IsWeb(destination))
                {
                    e.Cancel = true;
                }
                else
                {
                    if (string.Equals(_pendingSharedNavigation, destination.AbsoluteUri, StringComparison.Ordinal))
                    {
                        _pendingSharedNavigation = null;
                    }
                    else if (e.IsUserInitiated && !e.IsRedirected)
                    {
                        _followingRoom = false;
                    }
                    _navigationSequence++;
                    _view.ZoomFactor = AddressInput.IsLiveRoom(destination) ? 0.84 : 1.0;
                }
            };
            web.SourceChanged += (_, _) =>
            {
                _address.Text = web.Source;
                _back.Enabled = web.CanGoBack;
                _forward.Enabled = web.CanGoForward;
                UpdateLiveRoomSwitcher(web.Source);
            };
            web.HistoryChanged += (_, _) =>
            {
                _back.Enabled = web.CanGoBack;
                _forward.Enabled = web.CanGoForward;
            };
            web.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                if (e.IsUserInitiated && Uri.TryCreate(e.Uri, UriKind.Absolute, out var destination) &&
                    AddressInput.IsWeb(destination))
                {
                    Navigate(destination, shared: false);
                }
            };
            web.NavigationCompleted += (_, e) =>
            {
                SetStatus(e.IsSuccess ? "" : $"网页加载失败 · {e.WebErrorStatus}");
                Log($"Navigation success={e.IsSuccess}; http={e.HttpStatusCode}; error={e.WebErrorStatus}");
                if (e.IsSuccess && Uri.TryCreate(web.Source, UriKind.Absolute, out var source) &&
                    AddressInput.IsLiveRoom(source))
                {
                    _ = FindLivePlayerAsync(_navigationSequence);
                }
            };
            web.ContainsFullScreenElementChanged += (_, _) => SetFullscreen(web.ContainsFullScreenElement);
            web.ProcessFailed += (_, e) =>
            {
                SetStatus("网页进程退出。可尝试刷新页面。");
                Log($"Browser process failed: {e.ProcessFailedKind}");
            };
            if (_diagnostics)
            {
                web.IsDocumentPlayingAudioChanged += (_, _) =>
                    Log($"Web audio active={web.IsDocumentPlayingAudio}; muted={web.IsMuted}");
            }
            Log($"WebView2 {environment.BrowserVersionString}");
            NavigateWeb(web, _target);
        }
        catch (Exception exception)
        {
            if (!IsDisposed)
            {
                SetStatus("浏览器启动失败。请检查 WebView2 Runtime 后刷新。");
            }
            Log($"WebView2 initialization failed: {exception.Message}");
        }
        finally
        {
            _initializing = false;
        }
    }

    private void SubmitAddress()
    {
        var target = AddressInput.Resolve(_address.Text);
        if (target is null)
        {
            SetStatus("可输入 HTTP/HTTPS 网址或搜索关键词。");
            return;
        }
        Navigate(target, shared: false);
    }

    private void Navigate(Uri target, bool shared)
    {
        _target = target;
        _followingRoom = shared;
        _pendingSharedNavigation = null;
        SetStatus("");
        UpdateLiveRoomSwitcher(target);
        if (_view.CoreWebView2 is { } web)
        {
            if (Uri.TryCreate(web.Source, UriKind.Absolute, out var current) &&
                AddressInput.IsSameLiveRoom(target, current))
            {
                _ = FindLivePlayerAsync(_navigationSequence);
            }
            else if (!string.Equals(web.Source, target.AbsoluteUri, StringComparison.Ordinal))
            {
                NavigateWeb(web, target);
            }
        }
        else
        {
            _ = InitializeAsync();
        }
    }

    private void NavigateWeb(CoreWebView2 web, Uri target)
    {
        _pendingSharedNavigation = _followingRoom ? target.AbsoluteUri : null;
        web.Navigate(target.AbsoluteUri);
    }

    private async Task FindLivePlayerAsync(int sequence)
    {
        try
        {
            for (var attempt = 0; attempt < 10 && sequence == _navigationSequence && !IsDisposed; attempt++)
            {
                if (_view.CoreWebView2 is not { } web)
                {
                    return;
                }
                var found = await web.ExecuteScriptAsync("""
                    (() => {
                      if (window.scrollY > 120) return true;
                      const candidates = Array.from(document.querySelectorAll('video'))
                        .filter(video => video.videoWidth >= 480 && video.readyState >= 2)
                        .map(video => ({ video, box: video.getBoundingClientRect() }))
                        .filter(item => item.box.width >= 280 && item.box.height >= 140)
                        .sort((a, b) => b.box.width * b.box.height - a.box.width * a.box.height);
                      if (!candidates.length) return false;
                      const { video, box } = candidates[0];
                      if (box.top < 48 || box.bottom > window.innerHeight) {
                        video.scrollIntoView({ block: 'center', inline: 'nearest' });
                      }
                      return true;
                    })()
                    """);
                if (found == "true")
                {
                    return;
                }
                await Task.Delay(800);
            }
        }
        catch (InvalidOperationException) { }
        catch (COMException) { }
    }

    private void SetFullscreen(bool fullscreen)
    {
        if (fullscreen && _restoreBounds is null)
        {
            _restoreBounds = Bounds;
            Padding = Padding.Empty;
            _titleBar.Hide();
            _toolbar.Hide();
            _sideBar.Hide();
            UpdateWindowRegion();
            Bounds = Screen.FromHandle(Handle).Bounds;
        }
        else if (!fullscreen && _restoreBounds is { } previous)
        {
            _restoreBounds = null;
            Padding = new Padding(FrameSide, FrameTop, FrameSide, FrameBottom);
            Bounds = previous;
            _sideBar.Show();
            _toolbar.Show();
            _titleBar.Show();
            UpdateWindowRegion();
            Invalidate();
        }
    }

    private async Task SampleMediaAsync()
    {
        _sampling = true;
        try
        {
            if (_view.CoreWebView2 is { } web)
            {
                var sample = await web.ExecuteScriptAsync("""
                    Array.from(document.querySelectorAll('video')).slice(0, 4).map(v => ({
                      time: Math.round(v.currentTime * 10) / 10, paused: v.paused, muted: v.muted,
                      ready: v.readyState, width: v.videoWidth, height: v.videoHeight,
                      error: v.error?.code ?? null, frames: v.getVideoPlaybackQuality?.().totalVideoFrames ?? 0
                    }))
                    """);
                Log($"Media {sample}");
            }
        }
        catch (InvalidOperationException) { }
        catch (COMException) { }
        finally
        {
            _sampling = false;
        }
    }

    private void InitializeLiveRoomMenu()
    {
        _liveRoomMenu.ShowImageMargin = false;
        _liveRoomMenu.ShowCheckMargin = true;
        _liveRoomMenu.BackColor = SlateChrome.SlateMid;
        _liveRoomMenu.ForeColor = SlateChrome.Cream;
        _liveRoomMenu.Font = _buttonFont;
        _liveRoomMenu.Renderer = new LiveRoomMenuRenderer(SlateChrome.Gold);
        foreach (var room in AddressInput.LiveRooms)
        {
            var item = new ToolStripMenuItem(room.DisplayName)
            {
                Tag = room,
                BackColor = SlateChrome.SlateMid,
                ForeColor = SlateChrome.Cream,
                Font = _buttonFont,
            };
            item.Click += (_, _) => Navigate(room.Address, shared: false);
            _liveRoomMenu.Items.Add(item);
        }
    }

    private void ShowLiveRoomMenu() =>
        _liveRoomMenu.Show(_liveRoom, new Point(0, _liveRoom.Height));

    private void UpdateLiveRoomSwitcher(string? source) =>
        UpdateLiveRoomSwitcher(Uri.TryCreate(source, UriKind.Absolute, out var uri) ? uri : null);

    private void UpdateLiveRoomSwitcher(Uri? uri)
    {
        var current = uri is not null ? AddressInput.FindLiveRoom(uri) : null;
        _liveRoom.Text = current is not null ? $"{current.Label} ▾" : "直播间 ▾";
        foreach (ToolStripItem entry in _liveRoomMenu.Items)
        {
            if (entry is ToolStripMenuItem item && item.Tag is LiveRoomOption room)
            {
                item.Checked = room.Address == current?.Address;
            }
        }
    }

    private void TriggerLocalOh()
    {
        var clipIndex = _ohSequence.TriggerLocal();
        ApplyOhPlayback(clipIndex);
        WriteOutput($"oh-played {clipIndex.ToString(CultureInfo.InvariantCulture)}");
    }

    private void PlayRemoteOh(int clipIndex)
    {
        if (_ohSequence.ApplyRemote(clipIndex))
        {
            ApplyOhPlayback(clipIndex);
        }
    }

    private void ApplyOhPlayback(int clipIndex)
    {
        _ohResetTimer.Stop();
        _ohPlayer.Play(clipIndex);
        _ohButton.Text = _ohSequence.ButtonLabel;
        if (_ohSequence.IsClimaxPlaying)
        {
            _ohClimaxGeneration = _ohSequence.Generation;
            _ohResetTimer.Start();
        }
    }

    private void WriteOutput(string line)
    {
        if (_output is null)
        {
            return;
        }
        try
        {
            _output.WriteLine(line);
        }
        catch (IOException exception)
        {
            Log($"Viewer output write failed: {exception.Message}");
        }
        catch (ObjectDisposedException) { }
    }

    private void AttachTitleBarDrag(Control control)
    {
        control.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || _restoreBounds is not null)
            {
                return;
            }
            if (e.Clicks >= 2)
            {
                ToggleMaximize();
                return;
            }
            if (_maximizedRestoreBounds is { } restored)
            {
                var ratio = Math.Clamp((double)e.X / Math.Max(1, Width), 0.1, 0.9);
                var cursor = Cursor.Position;
                _maximizedRestoreBounds = null;
                _maximizeButton.Text = "□";
                Padding = new Padding(FrameSide, FrameTop, FrameSide, FrameBottom);
                Bounds = new Rectangle(
                    cursor.X - (int)(restored.Width * ratio),
                    cursor.Y - TitleBarHeight / 2,
                    restored.Width,
                    restored.Height);
                UpdateWindowRegion();
            }
            GameWindow.BeginDragMove(Handle);
        };
    }

    private void ToggleMaximize()
    {
        if (_restoreBounds is not null)
        {
            return;
        }
        if (_maximizedRestoreBounds is { } previous)
        {
            _maximizedRestoreBounds = null;
            _maximizeButton.Text = "□";
            Padding = new Padding(FrameSide, FrameTop, FrameSide, FrameBottom);
            Bounds = previous;
        }
        else
        {
            _maximizedRestoreBounds = Bounds;
            _maximizeButton.Text = "❐";
            Padding = new Padding(6, 4, 6, 6);
            Bounds = Screen.FromHandle(Handle).WorkingArea;
        }
        UpdateWindowRegion();
        Invalidate();
    }

    private SlateButton CreateChromeButton(string label, string accessibleName, bool isDanger, Action action)
    {
        var button = new SlateButton(this, isDanger ? SlateButtonKind.ChromeDanger : SlateButtonKind.Chrome)
        {
            Text = label,
            AccessibleName = accessibleName,
            Font = _buttonFont,
            Dock = DockStyle.Fill,
            Margin = new Padding(2, 3, 2, 3),
        };
        button.Click += (_, _) => action();
        return button;
    }

    private SlateButton AddButton(string label, string accessibleName, int column, Action action, bool isPrimary = false)
    {
        var button = new SlateButton(this, isPrimary ? SlateButtonKind.Primary : SlateButtonKind.Standard)
        {
            Text = label,
            AccessibleName = accessibleName,
            Font = _buttonFont,
            Dock = DockStyle.Fill,
            Margin = new Padding(2, 3, 2, 3),
        };
        button.Click += (_, _) => action();
        _toolbar.Controls.Add(button, column, 0);
        return button;
    }

    private void SetStatus(string status)
    {
        _status.Text = status;
        _status.Visible = status.Length != 0;
    }

    private void Log(string message)
    {
        try
        {
            File.AppendAllText(_logPath, $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _ohResetTimer.Dispose();
            _ohPlayer.Dispose();
            _liveRoomMenu.Dispose();
            _tick.Dispose();
            _titleFont.Dispose();
            _buttonFont.Dispose();
            _regularFont.Dispose();
            _game?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class LiveRoomMenuRenderer(Color checkColor) : ToolStripProfessionalRenderer(new LiveRoomMenuColors())
    {
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, "✓", e.Item.Font, e.ImageRectangle, checkColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    private sealed class LiveRoomMenuColors : ProfessionalColorTable
    {
        private static readonly Color Background = Color.FromArgb(24, 32, 43);
        private static readonly Color Selected = Color.FromArgb(40, 52, 69);
        private static readonly Color Border = Color.FromArgb(42, 54, 70);

        public override Color ToolStripDropDownBackground => Background;
        public override Color ImageMarginGradientBegin => Background;
        public override Color ImageMarginGradientMiddle => Background;
        public override Color ImageMarginGradientEnd => Background;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Selected;
        public override Color MenuItemSelected => Selected;
        public override Color CheckBackground => Selected;
        public override Color CheckSelectedBackground => Selected;
    }
}
