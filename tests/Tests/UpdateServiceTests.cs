using Monitorizare.Server.Updates;

namespace Monitorizare.Tests;

public class UpdateServiceTests
{
    [Fact]
    public async Task AddPackage_ValidSigned_StoredAndLatest()
    {
        var (db, conn) = TestDb.Create(); using var _ = conn;
        var svc = TestPackages.Service(db);
        var (zip, m) = TestPackages.Signed("1.0.0");
        var (ok, err) = await svc.AddPackageAsync(zip, m);
        Assert.True(ok, err);
        Assert.Equal("1.0.0", (await svc.LatestAsync())!.Version);
    }

    [Fact]
    public async Task AddPackage_TamperedZip_Rejected()
    {
        var (db, conn) = TestDb.Create(); using var _ = conn;
        var svc = TestPackages.Service(db);
        var (zip, m) = TestPackages.Signed("1.0.0");
        zip[0] ^= 0xFF; // strică octeții → hash/semnătură nu mai corespund
        var (ok, _) = await svc.AddPackageAsync(zip, m);
        Assert.False(ok);
        Assert.Null(await svc.LatestAsync());
    }

    [Fact]
    public async Task AddPackage_NotNewerThanLatest_Rejected()
    {
        var (db, conn) = TestDb.Create(); using var _ = conn;
        var svc = TestPackages.Service(db);
        var newer = TestPackages.Signed("2.0.0");
        await svc.AddPackageAsync(newer.Zip, newer.Manifest);
        var older = TestPackages.Signed("1.5.0");
        var (ok, _) = await svc.AddPackageAsync(older.Zip, older.Manifest);
        Assert.False(ok);
        Assert.Equal("2.0.0", (await svc.LatestAsync())!.Version);
    }

    [Theory]
    [InlineData("1.0.1", "1.0.0", 1)]
    [InlineData("1.0.0", "1.0.0", 0)]
    [InlineData("1.2.0", "1.10.0", -1)]
    public void CompareVersions_Semver(string a, string b, int sign) =>
        Assert.Equal(sign, Math.Sign(UpdateService.CompareVersions(a, b)));
}
