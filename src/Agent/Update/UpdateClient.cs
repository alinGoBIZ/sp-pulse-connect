using System.Net;
using System.Net.Http.Json;
using Monitorizare.Shared;

namespace Monitorizare.Agent.Update;

/// <summary>Accesul agentului la endpointurile de actualizare ale serverului.</summary>
public class UpdateClient(HttpClient http)
{
    /// <summary>Manifestul „latest", sau null dacă serverul nu are niciun pachet (204) ori e inaccesibil.</summary>
    public async Task<UpdateManifestDto?> GetManifestAsync()
    {
        try
        {
            var resp = await http.GetAsync("api/agent/update/manifest");
            if (resp.StatusCode == HttpStatusCode.NoContent || !resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadFromJsonAsync<UpdateManifestDto>();
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
    }

    /// <summary>Octeții pachetului pentru o versiune, sau null dacă lipsește ori serverul e inaccesibil.</summary>
    public async Task<byte[]?> DownloadAsync(string version)
    {
        try
        {
            var resp = await http.GetAsync($"api/agent/update/package?version={Uri.EscapeDataString(version)}");
            if (!resp.IsSuccessStatusCode) return null;
            return await resp.Content.ReadAsByteArrayAsync();
        }
        catch (HttpRequestException) { return null; }
        catch (TaskCanceledException) { return null; }
    }
}
