using System.Text;
using Microsoft.Extensions.Configuration;
using Monitorizare.Server.Data;
using Monitorizare.Server.Updates;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

/// <summary>Ajutor de test: pachete semnate cu o cheie de test + un UpdateService care verifică cu acea cheie.</summary>
public static class TestPackages
{
    private static readonly (string Pub, string Priv) Keys = PackageSigning.GenerateKeyPairPem();

    /// <summary>Cheia publică de test (TestServer o injectează în UpdateService ca să accepte pachetele semnate aici).</summary>
    public static string PublicPem => Keys.Pub;

    public static (byte[] Zip, UpdateManifestDto Manifest) Signed(string version)
    {
        var zip = Encoding.UTF8.GetBytes("pkg-" + version);
        using var priv = PackageSigning.LoadPrivateKeyPem(Keys.Priv);
        var m = new UpdateManifestDto(version, PackageSigning.Sha256Hex(zip), PackageSigning.Sign(zip, priv));
        return (zip, m);
    }

    public static UpdateService Service(AppDb db)
    {
        var dir = Path.Combine(Path.GetTempPath(), "mon-test-updates", Guid.NewGuid().ToString("N"));
        var cfg = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:Root"] = dir }).Build();
        return new UpdateService(db, cfg, () => PackageSigning.LoadPublicKeyPem(Keys.Pub));
    }
}
