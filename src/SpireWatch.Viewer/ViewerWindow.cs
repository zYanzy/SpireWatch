using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using SpireWatch.Shared;

namespace SpireWatch.Viewer;

internal sealed class ViewerWindow : Form
{
    private const int CompactHeight = 40;
    private readonly Process? _game;
    private readonly bool _integrated;
    private readonly string _profile;
    private readonly string _logPath;
    private readonly bool _diagnostics = Environment.GetEnvironmentVariable("SPIREWATCH_DIAGNOSTICS") == "1";
    private readonly WebView2 _view = new() { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(31, 28, 35) };
    private readonly TextBox _address = new() { Dock = DockStyle.Fill, PlaceholderText = "输入网址或搜索关键词" };
    private readonly Label _status = new() { Dock = DockStyle.Bottom, Height = 24, TextAlign = ContentAlignment.MiddleLeft, Visible = false };
    private readonly System.Windows.Forms.Timer _tick = new() { Interval = 350 };
    private readonly TableLayoutPanel _toolbar;
    private readonly Button _back;
    private readonly Button _forward;
    private Uri _target = AddressInput.LiveRoom;
    private string? _pendingSharedNavigation;
    private Rectangle? _restoreBounds;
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
        ClientSize = new Size(1060, 660);
        MinimumSize = new Size(500, 340);
        FormBorderStyle = FormBorderStyle.Sizable;
        ShowInTaskbar = !_integrated;
        TopMost = _integrated;

        var background = Color.FromArgb(31, 28, 35);
        var foreground = Color.FromArgb(238, 229, 216);
        _toolbar = new TableLayoutPanel { Dock = DockStyle.Top, Height = CompactHeight, BackColor = background, ColumnCount = 7 };
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 56));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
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
        AddButton("6657", "打开斗鱼 6657", 3, () => Navigate(AddressInput.LiveRoom, shared: false));
        _toolbar.Controls.Add(_address, 4, 0);
        AddButton("前往", "前往地址或搜索", 5, SubmitAddress);
        AddButton("收起", "收起浏览器", 6, HideViewer);
        _address.BackColor = Color.FromArgb(54, 47, 55);
        _address.ForeColor = foreground;
        _address.BorderStyle = BorderStyle.FixedSingle;
        _address.Margin = new Padding(4, 9, 4, 4);
        _address.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SubmitAddress();
            }
        };
        _status.BackColor = background;
        _status.ForeColor = foreground;
        Controls.Add(_view);
        Controls.Add(_status);
        Controls.Add(_toolbar);
        _tick.Tick += (_, _) => Tick();
    }

    protected override bool ShowWithoutActivation => _integrated;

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
                        await output.WriteLineAsync($"page {number.ToString(CultureInfo.InvariantCulture)} {response}");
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
            (foreground == gameWindow || foreground == Handle);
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
        if (_view.CoreWebView2 is { } web)
        {
            if (AddressInput.IsLiveRoom(target) && Uri.TryCreate(web.Source, UriKind.Absolute, out var current) &&
                AddressInput.IsLiveRoom(current))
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
            _toolbar.Hide();
            FormBorderStyle = FormBorderStyle.None;
            Bounds = Screen.FromHandle(Handle).Bounds;
        }
        else if (!fullscreen && _restoreBounds is { } previous)
        {
            _restoreBounds = null;
            FormBorderStyle = FormBorderStyle.Sizable;
            Bounds = previous;
            _toolbar.Show();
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

    private Button AddButton(string label, string accessibleName, int column, Action action)
    {
        var button = new Button
        {
            Text = label, AccessibleName = accessibleName, Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat, ForeColor = Color.FromArgb(238, 229, 216),
            BackColor = Color.FromArgb(53, 45, 54), Margin = new Padding(3, 5, 3, 5),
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
            _tick.Dispose();
            _game?.Dispose();
        }
        base.Dispose(disposing);
    }
}
