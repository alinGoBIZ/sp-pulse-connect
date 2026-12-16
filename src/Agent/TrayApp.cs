using Monitorizare.Agent.Tracking;
using Monitorizare.Agent.Upload;

namespace Monitorizare.Agent;

/// <summary>
/// Aplicația din tray: iconiță mereu vizibilă, meniu cu „Ce se colectează despre mine” și „Despre”.
/// Nu are opțiune „Ieșire” pentru angajat.
/// </summary>
public sealed class TrayApp : ApplicationContext
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan ConfigInterval = TimeSpan.FromMinutes(10);

    public static string StatusText(UploadStatus s) => s switch
    {
        UploadStatus.Ok => "Monitorizare activă",
        UploadStatus.Offline => "Monitorizare activă — server indisponibil, datele se păstrează local",
        UploadStatus.NotAuthorized => "Monitorizare inactivă — contactați managerul",
        _ => "",
    };

    private readonly NotifyIcon _icon;
    private readonly ActivityTracker _tracker;
    private readonly OfflineQueue _queue;
    private readonly Uploader _uploader;
    private readonly LocalHistory _history;
    private readonly System.Windows.Forms.Timer _tickTimer = new() { Interval = (int)TickInterval.TotalMilliseconds };
    private readonly System.Windows.Forms.Timer _flushTimer = new() { Interval = (int)FlushInterval.TotalMilliseconds };
    private readonly System.Windows.Forms.Timer _configTimer = new() { Interval = (int)ConfigInterval.TotalMilliseconds };
    private readonly System.Windows.Forms.Timer _shotTimer = new();
    private bool _screenshotsEnabled;
    private int _screenshotMinutes = 10;
    private bool _busy;

    public TrayApp(AgentSettings settings)
    {
        Directory.CreateDirectory(AgentSettings.DataDir);
        _queue = new OfflineQueue(Path.Combine(AgentSettings.DataDir, "queue.json"));
        _history = new LocalHistory(AgentSettings.DataDir);
        _tracker = new ActivityTracker(new Win32Probe(), TimeSpan.FromSeconds(300));
        _uploader = new Uploader(new HttpClient { BaseAddress = new Uri(settings.ServerUrl), Timeout = TimeSpan.FromSeconds(30) }, _queue, settings.Token);
        _uploader.Sent += batch => _history.Add(batch);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Ce se colectează despre mine", null, (_, _) => ShowMyData());
        menu.Items.Add("Despre", null, (_, _) => MessageBox.Show(
            "Agent de monitorizare a activității.\n\nÎnregistrează aplicația și fereastra activă și perioadele de inactivitate. " +
            "Nu înregistrează tastele apăsate și nici conținutul mesajelor.\n\nServer: " + settings.ServerUrl,
            "Despre", MessageBoxButtons.OK, MessageBoxIcon.Information));

        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Visible = true,
            ContextMenuStrip = menu,
            Text = StatusText(UploadStatus.Ok),
        };
        _icon.DoubleClick += (_, _) => ShowMyData();

        _tickTimer.Tick += (_, _) => _tracker.Tick(DateTime.UtcNow);
        _flushTimer.Tick += async (_, _) => await FlushAsync();
        _configTimer.Tick += async (_, _) => await RefreshConfigAsync();
        _shotTimer.Tick += async (_, _) => await TakeScreenshotAsync();

        _tracker.Tick(DateTime.UtcNow);
        _tickTimer.Start();
        _flushTimer.Start();
        _configTimer.Start();
        _ = RefreshConfigAsync();

        _icon.ShowBalloonTip(5000, "Monitorizare activă",
            "Se înregistrează aplicația activă și perioadele de inactivitate. Dublu-clic pe iconiță pentru detalii.", ToolTipIcon.Info);
    }

    private async Task FlushAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            _queue.Enqueue(_tracker.Drain(DateTime.UtcNow));
            SetStatus(await _uploader.FlushAsync());
        }
        finally { _busy = false; }
    }

    private async Task RefreshConfigAsync()
    {
        var cfg = await _uploader.GetConfigAsync();
        if (cfg is null) return;
        _tracker.IdleThreshold = TimeSpan.FromSeconds(cfg.IdleThresholdSeconds);
        _screenshotsEnabled = cfg.ScreenshotsEnabled;
        _screenshotMinutes = Math.Max(1, cfg.ScreenshotIntervalMinutes);
        _shotTimer.Interval = _screenshotMinutes * 60_000;
        _shotTimer.Enabled = _screenshotsEnabled;
    }

    private async Task TakeScreenshotAsync()
    {
        if (!_screenshotsEnabled) return;
        _icon.ShowBalloonTip(3000, "Captură de ecran", "Se face o captură de ecran.", ToolTipIcon.Info);
        await Task.Delay(3000);
        byte[] jpeg;
        try { jpeg = ScreenshotTaker.Capture(); }
        catch (Exception) { return; } // ecran blocat etc.
        await _uploader.UploadScreenshotAsync(jpeg);
    }

    private void SetStatus(UploadStatus s)
    {
        var text = StatusText(s);
        _icon.Text = text.Length > 63 ? text[..63] : text; // limită Windows pentru tooltip
        _icon.Icon = s == UploadStatus.NotAuthorized ? SystemIcons.Warning : SystemIcons.Information;
    }

    private void ShowMyData()
    {
        using var f = new MyDataForm(_history.Today(), _queue.Peek(int.MaxValue), _screenshotsEnabled, _screenshotMinutes);
        f.ShowDialog();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            // La oprirea Windows salvăm ce era în lucru.
            _queue.Enqueue(_tracker.Drain(DateTime.UtcNow));
            _icon.Visible = false;
            _icon.Dispose();
            _tickTimer.Dispose(); _flushTimer.Dispose(); _configTimer.Dispose(); _shotTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
