using System.Reflection;

namespace Monitorizare.Agent.Update;

/// <summary>Versiunea agentului și comparația semver.</summary>
public static class VersionInfo
{
    /// <summary>Versiunea curentă (din AssemblyInformationalVersion), ex. „1.0.0".</summary>
    public static string Current
    {
        get
        {
            var raw = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            // Elimină sufixul de build „+hash" dacă există.
            var plus = raw.IndexOf('+');
            return plus >= 0 ? raw[..plus] : raw;
        }
    }

    /// <summary>true dacă <paramref name="candidate"/> e strict mai nou decât <paramref name="current"/> (semver).</summary>
    public static bool IsNewer(string candidate, string current) =>
        Version.TryParse(candidate, out var c) && Version.TryParse(current, out var cur) && c > cur;
}
