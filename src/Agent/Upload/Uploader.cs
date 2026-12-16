using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Monitorizare.Shared;

namespace Monitorizare.Agent.Upload;

public enum UploadStatus { Ok, Offline, NotAuthorized }

/// <summary>Trimite coada la server în loturi de maxim 500; șterge din coadă doar ce serverul a confirmat.</summary>
public sealed class Uploader
{
    public const int BatchSize = 500;
    private readonly HttpClient _http;
    private readonly OfflineQueue _queue;

    public Uploader(HttpClient http, OfflineQueue queue, string token)
    {
        _http = http;
        _queue = queue;
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        // Agentul își raportează versiunea la fiecare cerere (serverul o afișează în panou).
        _http.DefaultRequestHeaders.Add("X-Agent-Version", Monitorizare.Agent.Update.VersionInfo.Current);
    }

    /// <summary>Apelat după fiecare lot trimis cu succes (pentru istoricul local „Ce se colectează”).</summary>
    public event Action<IReadOnlyList<ActivityDto>>? Sent;

    public async Task<UploadStatus> FlushAsync(CancellationToken ct = default)
    {
        while (true)
        {
            var batch = _queue.Peek(BatchSize);
            if (batch.Count == 0) return UploadStatus.Ok;

            HttpResponseMessage res;
            try { res = await _http.PostAsJsonAsync("api/agent/activity", batch, ct); }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return UploadStatus.Offline; }

            using (res)
            {
                if (res.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return UploadStatus.NotAuthorized;
                if (!res.IsSuccessStatusCode) return UploadStatus.Offline;
            }

            _queue.Remove(batch.Select(b => b.ClientSessionId));
            Sent?.Invoke(batch);
        }
    }

    public async Task<AgentConfigDto?> GetConfigAsync(CancellationToken ct = default)
    {
        try { return await _http.GetFromJsonAsync<AgentConfigDto>("api/agent/config", ct); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Trimite evenimente USB; true dacă serverul le-a primit.</summary>
    public async Task<bool> SendUsbAsync(IReadOnlyList<UsbEventDto> batch, CancellationToken ct = default)
    {
        if (batch.Count == 0) return true;
        try
        {
            using var res = await _http.PostAsJsonAsync("api/agent/usb", batch, ct);
            return res.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    /// <summary>Trimite numele documentelor deschise; true dacă serverul le-a primit.</summary>
    public async Task<bool> SendFilesAsync(IReadOnlyList<OpenFileDto> batch, CancellationToken ct = default)
    {
        if (batch.Count == 0) return true;
        try
        {
            using var res = await _http.PostAsJsonAsync("api/agent/files", batch, ct);
            return res.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    /// <summary>Trimite segmentele de taste; true dacă serverul le-a primit.</summary>
    public async Task<bool> SendKeysAsync(IReadOnlyList<KeystrokeDto> batch, CancellationToken ct = default)
    {
        if (batch.Count == 0) return true;
        try
        {
            using var res = await _http.PostAsJsonAsync("api/agent/keys", batch, ct);
            return res.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    public async Task<bool> UploadScreenshotAsync(byte[] jpeg, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(jpeg), "file", "screenshot.jpg" } };
        try
        {
            using var res = await _http.PostAsync("api/agent/screenshot", form, ct);
            return res.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }
}
