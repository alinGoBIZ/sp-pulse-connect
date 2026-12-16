using System.Text;
using Monitorizare.Shared;

namespace Monitorizare.Tests;

public class PackageSigningTests
{
    [Fact]
    public void SignThenVerify_Roundtrips()
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var data = new byte[] { 1, 2, 3, 4, 5 };
        var sig = PackageSigning.Sign(data, PackageSigning.LoadPrivateKeyPem(priv));
        Assert.True(PackageSigning.Verify(data, sig, PackageSigning.LoadPublicKeyPem(pub)));
    }

    [Fact]
    public void Verify_TamperedData_Fails()
    {
        var (pub, priv) = PackageSigning.GenerateKeyPairPem();
        var sig = PackageSigning.Sign(new byte[] { 1, 2, 3 }, PackageSigning.LoadPrivateKeyPem(priv));
        Assert.False(PackageSigning.Verify(new byte[] { 1, 2, 9 }, sig, PackageSigning.LoadPublicKeyPem(pub)));
    }

    [Fact]
    public void Sha256Hex_KnownVector()
    {
        // SHA-256 al șirului "abc" (vector standard).
        var hex = PackageSigning.Sha256Hex(Encoding.ASCII.GetBytes("abc"));
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hex);
    }
}
