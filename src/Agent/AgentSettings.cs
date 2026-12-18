using System.Text.Json;

namespace Monitorizare.Agent;

/// <summary>Setări locale din <c>agent.json</c>, aflat lângă executabil.</summary>
public sealed record AgentSettings(string ServerUrl, string Token)
{
    public static string DataDir { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SPPulseConnect");

    public static AgentSettings? Load(out string error)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "agent.json");
        error = "";
        if (!File.Exists(path)) { error = $"Lipsește fișierul de configurare:\n{path}"; return null; }
        try
        {
            var s = JsonSerializer.Deserialize<AgentSettings>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (s is null || string.IsNullOrWhiteSpace(s.ServerUrl) || string.IsNullOrWhiteSpace(s.Token))
            {
                error = "agent.json trebuie să conțină ServerUrl și Token.";
                return null;
            }
            if (!Uri.TryCreate(s.ServerUrl, UriKind.Absolute, out var url) ||
                (url.Scheme != Uri.UriSchemeHttps && !(url.IsLoopback && url.Scheme == Uri.UriSchemeHttp)))
            {
                error = "ServerUrl trebuie să folosească HTTPS (HTTP permis doar pe localhost pentru dezvoltare).";
                return null;
            }
            return s with { ServerUrl = s.ServerUrl.TrimEnd('/') + "/" };
        }
        catch (JsonException ex) { error = $"agent.json nu este valid: {ex.Message}"; return null; }
    }
}

