using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Monitorizare.Server.Api;
using Monitorizare.Server.Data;
using Monitorizare.Shared;

namespace Monitorizare.Server.Updates;

/// <summary>Păstrarea și validarea pachetelor de agent: adaugă (cu verificare de semnătură + no-downgrade) și întoarce „latest".</summary>
public class UpdateService
{
    private readonly AppDb _db;
    private readonly string _updatesDir;
    private readonly Func<RSA> _publicKey;

    public UpdateService(AppDb db, IConfiguration cfg, Func<RSA>? publicKey = null)
    {
        _db = db;
        _updatesDir = Path.Combine(AgentEndpoints.StorageRoot(cfg), "updates");
        _publicKey = publicKey ?? ServerKeys.PublicKey;
    }

    /// <summary>Pachetul cu versiunea semver maximă, sau null dacă nu există niciunul.</summary>
    public async Task<AgentPackage?> LatestAsync()
    {
        var all = await _db.AgentPackages.ToListAsync();
        return all.OrderByDescending(p => p.Version, Comparer<string>.Create(CompareVersions)).FirstOrDefault();
    }

    /// <summary>Validează și stochează un pachet. Întoarce (false, motiv) dacă hash-ul, semnătura, versiunea sau regula de no-downgrade nu trec.</summary>
    public async Task<(bool Ok, string? Error)> AddPackageAsync(byte[] zip, UpdateManifestDto m)
    {
        if (!string.Equals(PackageSigning.Sha256Hex(zip), m.Sha256, StringComparison.OrdinalIgnoreCase))
            return (false, "Hash-ul pachetului nu corespunde manifestului.");
        using (var pub = _publicKey())
            if (!PackageSigning.Verify(zip, m.SignatureB64, pub))
                return (false, "Semnătura pachetului este invalidă.");
        if (!Version.TryParse(m.Version, out _))
            return (false, "Versiune invalidă (se așteaptă MAJOR.MINOR.PATCH).");

        var latest = await LatestAsync();
        if (latest is not null && CompareVersions(m.Version, latest.Version) <= 0)
            return (false, $"Versiunea {m.Version} nu este mai nouă decât {latest.Version}.");

        Directory.CreateDirectory(_updatesDir);
        var file = Path.Combine(_updatesDir, $"agent-{m.Version}.zip");
        await File.WriteAllBytesAsync(file, zip);
        _db.AgentPackages.Add(new AgentPackage
        {
            Version = m.Version,
            Sha256 = m.Sha256,
            SignatureB64 = m.SignatureB64,
            FilePath = file,
            UploadedUtc = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync();
        return (true, null);
    }

    /// <summary>Compară două versiuni semver MAJOR.MINOR.PATCH.</summary>
    public static int CompareVersions(string a, string b) => Version.Parse(a).CompareTo(Version.Parse(b));
}
