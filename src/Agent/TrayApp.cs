using System.Net.Http.Headers;
using Monitorizare.Agent.Tracking;
using Monitorizare.Agent.Update;
using Monitorizare.Agent.Upload;

namespace Monitorizare.Agent;

/// <summary>
/// Aplicația din tray: iconiță mereu vizibilă, meniu cu „Ce se colectează despre mine” și „Despre”.
/// Angajatul poate suspenda colectarea local și poate ieși.
/// </summary>
public sealed class TrayApp : ApplicationContext
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan ConfigInterval = TimeSpan.FromMinutes(1);

    public static string StatusText(UploadStatus s) => s switch
    {
        UploadStatus.Ok => "SP Pulse Connect — activ",
        UploadStatus.Offline => "SP Pulse Connect — oprit, server indisponibil",
        UploadStatus.NotAuthorized => "SP Pulse Connect — inactiv, contactați managerul",
        _ => "",
    };

    private readonly NotifyIcon _icon;
    private readonly IWindowProbe _probe;
    private readonly ActivityTracker _tracker;
    private readonly UsbWatcher _usb = new();
    private readonly List<Monitorizare.Shared.UsbEventDto> _usbPending = new();
    private readonly OfflineQueue _queue;
    private readonly Uploader _uploader;
    private readonly LocalHistory _history;
    private readonly System.Windows.Forms.Timer _tickTimer = new() { Interval = (int)TickInterval.TotalMilliseconds };
    private readonly System.Windows.Forms.Timer _flushTimer = new() { Interval = (int)FlushInterval.TotalMilliseconds };
    private readonly System.Windows.Forms.Timer _configTimer = new() { Interval = (int)ConfigInterval.TotalMilliseconds };
    private bool _authorized;
    private DateTime _authorizationExpiresUtc;
    private bool _paused;
    private Monitorizare.Shared.AgentConfigDto? _config;
    private bool _busy;
    private readonly UpdateClient _update;
    private readonly string _installDir = AppContext.BaseDirectory;
    private readonly string _markerPath = Path.Combine(AgentSettings.DataDir, "started.ok");
    private bool _updating;
    private bool _refreshing;
    private bool _disposed;

    public TrayApp(AgentSettings settings)
    {
        Directory.CreateDirectory(AgentSettings.DataDir);
        var updateHttp = new HttpClient { BaseAddress = new Uri(settings.ServerUrl), Timeout = TimeSpan.FromMinutes(5) };
        updateHttp.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", settings.Token);
        updateHttp.DefaultRequestHeaders.Add("X-Agent-Version", VersionInfo.Current);
        _update = new UpdateClient(updateHttp);
        _queue = new OfflineQueue(Path.Combine(AgentSettings.DataDir, "queue.json"));
        _history = new LocalHistory(AgentSettings.DataDir);
        _history.PurgeExpired();
        _probe = new Win32Probe();
        _tracker = new ActivityTracker(_probe, TimeSpan.FromSeconds(300));
        _uploader = new Uploader(new HttpClient { BaseAddress = new Uri(settings.ServerUrl), Timeout = TimeSpan.FromSeconds(30) }, _queue, settings.Token);
        _uploader.Sent += batch => _history.Add(batch);
        _queue.Clear(); // nu retrimitem date vechi colectate înainte de autorizare

        var menu = new ContextMenuStrip();
        menu.Items.Add("Ce se colectează despre mine", null, (_, _) => ShowMyData());
        var pause = new ToolStripMenuItem("Pauză monitorizare");
        pause.Click += (_, _) =>
        {
            _paused = !_paused;
            pause.Text = _paused ? "Reia monitorizarea" : "Pauză monitorizare";
            if (_paused) StopCollection();
            else _ = RefreshConfigAsync();
        };
        menu.Items.Add(pause);
        menu.Items.Add("Ieșire", null, (_, _) => Application.Exit());
        menu.Items.Add("Despre", null, (_, _) => MessageBox.Show(
            "SP Pulse Connect — agent de monitorizare a activității.\n\nÎnregistrează numele aplicației, perioadele de inactivitate și evenimente USB, doar în programul configurat. " +
            "Nu citește text tastat, titluri de ferestre, documente, cameră sau microfon.\n\nVersiune: " + VersionInfo.Current + "\nServer: " + settings.ServerUrl,
            "Despre SP Pulse Connect", MessageBoxButtons.OK, MessageBoxIcon.Information));

        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Visible = true,
            ContextMenuStrip = menu,
            Text = "SP Pulse Connect — în așteptarea autorizării",
        };
        _icon.DoubleClick += (_, _) => ShowMyData();

        _tickTimer.Tick += (_, _) =>
        {
            var now = DateTime.UtcNow;
            if (CanCollect(now)) _tracker.Tick(now);
            else _tracker.Reset();
        };
        _flushTimer.Tick += async (_, _) => await FlushAsync();
        _configTimer.Tick += async (_, _) => await RefreshConfigAsync();

        _tickTimer.Start();
        _flushTimer.Start();
        _configTimer.Start();
        _ = RefreshConfigAsync();

        _icon.ShowBalloonTip(5000, "SP Pulse Connect",
            "Monitorizarea pornește numai după autorizare. Dublu-clic pentru detalii sau pauză.", ToolTipIcon.Info);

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
            if (!CanCollect(DateTime.UtcNow)) { StopCollection(); return; }
            _queue.Enqueue(_tracker.Drain(DateTime.UtcNow));
            var status = await _uploader.FlushAsync();
            if (_disposed) return;
            SetStatus(status);
            if (status != UploadStatus.Ok) { _authorized = false; StopCollection(); return; }
            if (!CanCollect(DateTime.UtcNow)) { StopCollection(); return; }
            _usbPending.AddRange(_usb.Poll(DateTime.UtcNow));
            if (await _uploader.SendUsbAsync(_usbPending)) _usbPending.Clear();
            else { _authorized = false; StopCollection(); }
        }
        finally { _busy = false; }
    }

    private async Task RefreshConfigAsync()
    {
        if (_refreshing || _disposed) return;
        _refreshing = true;
        try
        {
        var cfg = await _uploader.GetConfigAsync();
        if (_disposed) return;
        var wasCollecting = CanCollect(DateTime.UtcNow);
        _config = cfg;
        _authorized = cfg is not null;
        _authorizationExpiresUtc = DateTime.UtcNow.AddSeconds(90);
        if (cfg is null) { StopCollection(); SetStatus(UploadStatus.NotAuthorized); }
        else
        {
            _tracker.IdleThreshold = TimeSpan.FromSeconds(cfg.IdleThresholdSeconds);
            if (!CanCollect(DateTime.UtcNow)) StopCollection();
            else { if (!wasCollecting) _usb.Poll(DateTime.UtcNow); SetStatus(UploadStatus.Ok); }
        }
        await CheckForUpdateAsync();
        }
        finally { _refreshing = false; }
    }

    private bool CanCollect(DateTime nowUtc) => _authorized && nowUtc < _authorizationExpiresUtc && !_paused && !_disposed && _config is not null && _config.IsWithinWorkSchedule(nowUtc);

    private void StopCollection()
    {
        _tracker.Reset();
        _queue.Clear();
        _usbPending.Clear();
        _usb.Poll(DateTime.UtcNow);
        _icon.Text = "SP Pulse Connect — monitorizare oprită";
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

    private void SetStatus(UploadStatus s)
    {
        var text = StatusText(s);
        _icon.Text = text.Length > 63 ? text[..63] : text; // limită Windows pentru tooltip
        _icon.Icon = s == UploadStatus.NotAuthorized ? SystemIcons.Warning : SystemIcons.Information;
    }

    private void ShowMyData()
    {
        using var f = new MyDataForm(_history.Today(), _queue.Peek(int.MaxValue), CanCollect(DateTime.UtcNow));
        f.ShowDialog();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            StopCollection();
            _icon.Visible = false;
            _icon.Dispose();
            _tickTimer.Dispose(); _flushTimer.Dispose(); _configTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}

