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
