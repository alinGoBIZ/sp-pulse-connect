using Monitorizare.Agent.Update;

namespace Monitorizare.Tests;

public class VersionInfoTests
{
    [Theory]
    [InlineData("1.0.1", "1.0.0", true)]
    [InlineData("1.0.0", "1.0.0", false)]
    [InlineData("1.2.0", "1.10.0", false)]
    [InlineData("2.0.0", "1.9.9", true)]
    public void IsNewer_Semver(string candidate, string current, bool expected) =>
        Assert.Equal(expected, VersionInfo.IsNewer(candidate, current));
}
