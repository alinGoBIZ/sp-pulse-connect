using Monitorizare.Agent.Update;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class UpdateInstallerTests
{
    private static (byte[] Zip, UpdateManifestDto M, string Pub) Make(string version, byte[]? overrideZip = null)
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var zip = overrideZip ?? new byte[] { 9, 8, 7, 6 };
        using var key = PackageSigning.LoadPrivateKeyPem(priv);
        var m = new UpdateManifestDto(version, PackageSigning.Sha256Hex(zip), PackageSigning.Sign(zip, key));
        return (zip, m, pub);
    }

    [Fact]
    public void TryVerify_GoodPackage_True()
    {
        var (zip, m, pub) = Make("1.0.0");
        using var rsa = PackageSigning.LoadPublicKeyPem(pub);
        Assert.True(new UpdateInstaller().TryVerify(zip, m, rsa));
    }

    [Fact]
    public void TryVerify_TamperedZip_False()
    {
        var (zip, m, pub) = Make("1.0.0");
        using var rsa = PackageSigning.LoadPublicKeyPem(pub);
        var bad = (byte[])zip.Clone(); bad[0] ^= 0xFF;
        Assert.False(new UpdateInstaller().TryVerify(bad, m, rsa));
    }
}
