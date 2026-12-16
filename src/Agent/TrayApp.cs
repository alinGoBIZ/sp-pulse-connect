using System.Net.Http.Headers;
using Monitorizare.Agent.Tracking;
using Monitorizare.Agent.Update;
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
        UploadStatus.Ok => "SP Pulse Connect — activ",
        UploadStatus.Offline => "SP Pulse Connect — activ, server indisponibil, datele se păstrează local",
        UploadStatus.NotAuthorized => "SP Pulse Connect — inactiv, contactați managerul",
        _ => "",
    };

    private readonly NotifyIcon _icon;
    private readonly IWindowProbe _probe;
    private readonly ActivityTracker _tracker;
    private readonly UsbWatcher _usb = new();
    private readonly OpenFileCollector _files = new();
    private readonly List<Monitorizare.Shared.UsbEventDto> _usbPending = new();
    private readonly List<Monitorizare.Shared.KeystrokeDto> _keysPending = new();
    private readonly List<Monitorizare.Shared.KeystrokeDto> _keysToday = new();
    private readonly KeyboardHook _keyHook = new();
    private KeystrokeBuffer _keyBuffer = null!;
    private bool _keystrokesEnabled;
    private bool _keyHookStarted;
    private static readonly string[] ExcludedApps = { "KeePass", "1Password", "Bitwarden" };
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
    private readonly UpdateClient _update;
    private readonly string _installDir = AppContext.BaseDirectory;
    private readonly string _markerPath = Path.Combine(AgentSettings.DataDir, "started.ok");
    private bool _updating;

    public TrayApp(AgentSettings settings)
    {
        Directory.CreateDirectory(AgentSettings.DataDir);
        var updateHttp = new HttpClient { BaseAddress = new Uri(settings.ServerUrl), Timeout = TimeSpan.FromMinutes(5) };
        updateHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
        updateHttp.DefaultRequestHeaders.Add("X-Agent-Version", VersionInfo.Current);
        _update = new UpdateClient(updateHttp);
        _queue = new OfflineQueue(Path.Combine(AgentSettings.DataDir, "queue.json"));
        _history = new LocalHistory(AgentSettings.DataDir);
        _probe = new Win32Probe();
        _tracker = new ActivityTracker(_probe, TimeSpan.FromSeconds(300));
        _keyBuffer = new KeystrokeBuffer(() => _probe.GetForeground(), ExcludedApps);
        _keyHook.KeyTyped += c => { if (_keystrokesEnabled) _keyBuffer.Append(c, DateTime.UtcNow); };
        _uploader = new Uploader(new HttpClient { BaseAddress = new Uri(settings.ServerUrl), Timeout = TimeSpan.FromSeconds(30) }, _queue, settings.Token);
        _uploader.Sent += batch => _history.Add(batch);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Ce se colectează despre mine", null, (_, _) => ShowMyData());
        menu.Items.Add("Despre", null, (_, _) => MessageBox.Show(
            "SP Pulse Connect — agent de monitorizare a activității.\n\nÎnregistrează aplicația și fereastra activă, perioadele de inactivitate, " +
            "numele documentelor deschise (din titlul ferestrei) și conectarea/deconectarea stick-urilor USB. " +
            "Nu citește conținutul fișierelor și nici al mesajelor.\n\nVersiune: " + VersionInfo.Current + "\nServer: " + settings.ServerUrl,
            "Despre SP Pulse Connect", MessageBoxButtons.OK, MessageBoxIcon.Information));

        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Visible = true,
            ContextMenuStrip = menu,
            Text = StatusText(UploadStatus.Ok),
        };
        _icon.DoubleClick += (_, _) => ShowMyData();

        _tickTimer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            _tracker.Tick(now);
            var fg = _probe.GetForeground();
            _files.Observe(fg.Process, fg.Title, now); // numele documentului din titlu (fără conținut)
        };
        _flushTimer.Tick += async (_, _) => await FlushAsync();
        _configTimer.Tick += async (_, _) => await RefreshConfigAsync();
        _shotTimer.Tick += async (_, _) => await TakeScreenshotAsync();

        _tracker.Tick(DateTime.UtcNow);
        _tickTimer.Start();
        _flushTimer.Start();
        _configTimer.Start();
        _ = RefreshConfigAsync();

        _icon.ShowBalloonTip(5000, "SP Pulse Connect",
            "Se înregistrează aplicația activă și perioadele de inactivitate. Dublu-clic pe iconiță pentru detalii.", ToolTipIcon.Info);

        // Abia acum — după ce iconița, temporizatoarele și prima configurare au pornit cu succes — scriem
        // markerul de pornire reușită. Dacă inițializarea de mai sus ar fi aruncat, markerul NU există și
        // updaterul revine la versiunea anterioară (rollback la inițializare parțială, nu doar la „nu pornește").
        try { File.WriteAllText(_markerPath, VersionInfo.Current); } catch { /* best-effort */ }
    }

    private async Task FlushAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            _queue.Enqueue(_tracker.Drain(DateTime.UtcNow));
            SetStatus(await _uploader.FlushAsync());

            // USB + documente deschise (best-effort; ClientId stabil → serverul deduplică la reîncercare).
            _usbPending.AddRange(_usb.Poll(DateTime.UtcNow));
            if (await _uploader.SendUsbAsync(_usbPending)) _usbPending.Clear();
            var files = _files.Pending();
            if (await _uploader.SendFilesAsync(files)) _files.Remove(files.Select(f => f.ClientId));

            if (_keystrokesEnabled)
            {
                var drained = _keyBuffer.Drain();
                _keysToday.AddRange(drained); // vizibil angajatului în „Ce se colectează”
                _keysPending.AddRange(drained);
                if (await _uploader.SendKeysAsync(_keysPending)) _keysPending.Clear();
            }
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

        _keystrokesEnabled = cfg.KeystrokesEnabled;
        if (_keystrokesEnabled && !_keyHookStarted) { _keyHook.Start(); _keyHookStarted = true; }
        else if (!_keystrokesEnabled && _keyHookStarted) { _keyHook.Dispose(); _keyHookStarted = false; _keyBuffer.Drain(); _keysPending.Clear(); }

        await CheckForUpdateAsync();
    }

    /// <summary>Dacă serverul oferă o versiune mai nouă și validă: o pregătește, lansează Updater.exe și iese.</summary>
    private async Task CheckForUpdateAsync()
    {
        if (_updating) return;
        try
        {
            var m = await _update.GetManifestAsync();
            if (m is null || !VersionInfo.IsNewer(m.Version, VersionInfo.Current)) return;

            var zip = await _update.DownloadAsync(m.Version);
            if (zip is null) return;

            using (var pub = AgentKeys.PublicKey())
                if (!new UpdateInstaller().TryVerify(zip, m, pub)) return; // pachet nevalid → ignoră

            var updaterSrc = Path.Combine(_installDir, "Updater.exe");
            if (!File.Exists(updaterSrc)) return; // build fără updater (ex. dezvoltare)

            _updating = true;

            // Extrage noul pachet în staging.
            var staging = Path.Combine(AgentSettings.DataDir, "staging", m.Version);
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
            Directory.CreateDirectory(staging);
            var zipPath = Path.Combine(AgentSettings.DataDir, $"agent-{m.Version}.zip");
            await File.WriteAllBytesAsync(zipPath, zip);
            System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, staging, overwriteFiles: true);
            File.Delete(zipPath);

            // Copiază Updater.exe într-un loc temporar (ca să nu fie blocat când copiază peste folderul curent).
            var upTmp = Path.Combine(Path.GetTempPath(), "mon-updater");
            Directory.CreateDirectory(upTmp);
            var upExe = Path.Combine(upTmp, "Updater.exe");
            File.Copy(updaterSrc, upExe, overwrite: true);

            var psi = new System.Diagnostics.ProcessStartInfo(upExe) { UseShellExecute = true };
            psi.ArgumentList.Add("--current"); psi.ArgumentList.Add(_installDir);
            psi.ArgumentList.Add("--staging"); psi.ArgumentList.Add(staging);
            psi.ArgumentList.Add("--backup"); psi.ArgumentList.Add(Path.Combine(AgentSettings.DataDir, "backup"));
            psi.ArgumentList.Add("--exe"); psi.ArgumentList.Add(Path.Combine(_installDir, "Agent.exe"));
            psi.ArgumentList.Add("--marker"); psi.ArgumentList.Add(_markerPath);
            psi.ArgumentList.Add("--wait-pid"); psi.ArgumentList.Add(Environment.ProcessId.ToString());
            System.Diagnostics.Process.Start(psi);

            // Ieși ca updaterul să poată înlocui fișierele.
            _icon.Visible = false;
            Application.Exit();
        }
        catch (Exception)
        {
            _updating = false; // reîncearcă la ciclul următor
        }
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
        using var f = new MyDataForm(_history.Today(), _queue.Peek(int.MaxValue), _screenshotsEnabled, _screenshotMinutes, _keysToday, _keystrokesEnabled);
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
            _keyHook.Dispose();
            _tickTimer.Dispose(); _flushTimer.Dispose(); _configTimer.Dispose(); _shotTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}
