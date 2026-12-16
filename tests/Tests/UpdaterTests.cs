using Monitorizare.Updater;

namespace Monitorizare.Tests;

public class UpdaterTests
{
    [Theory]
    [InlineData(true, 5, 30, false)]   // started.ok văzut → fără rollback
    [InlineData(false, 30, 30, true)]  // fără marcaj la timeout → rollback
    [InlineData(false, 10, 30, false)] // încă așteptăm
    public void ShouldRollback_Logic(bool seen, int waitedS, int timeoutS, bool expected) =>
        Assert.Equal(expected, UpdatePlan.ShouldRollback(seen, TimeSpan.FromSeconds(waitedS), TimeSpan.FromSeconds(timeoutS)));
}

public class UpdatePathsTests
{
    [Theory]
    [InlineData(@"C:\src", @"C:\dst", @"C:\src\sub\file.dll", @"C:\dst\sub\file.dll")]
    // „to” conține segmentul rădăcinii („src”) — maparea trebuie să rămână corectă.
    [InlineData(@"C:\src", @"C:\dst\src", @"C:\src\a.dll", @"C:\dst\src\a.dll")]
    // nume de fișier care repetă ultimul segment al rădăcinii.
    [InlineData(@"C:\app", @"C:\new", @"C:\app\app.dll", @"C:\new\app.dll")]
    public void MapInto_MapsRelativeToDest(string from, string to, string path, string expected) =>
        Assert.Equal(expected, UpdatePaths.MapInto(from, to, path));
}
