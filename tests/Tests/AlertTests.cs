using Monitorizare.Server.Alerts;
using Monitorizare.Server.Reports;

namespace Monitorizare.Tests;

public class AlertTests
{
    private static DaySummary Day(int id, string name, TimeSpan active, TimeSpan idle, TimeSpan productive) =>
        new(id, name, new DateOnly(2026, 12, 16), active, idle, productive, 0, []);

    private static LiveStatus Live(int id, string name, DateTime? lastSeen) =>
        new(id, name, LiveState.Offline, lastSeen);

    [Fact]
    public void UnproductiveOver_Fires()
    {
        var rules = new[] { new AlertRule { Type = AlertType.UnproductiveOver, Threshold = 60 } };
        var today = new[] { Day(1, "Ana", active: TimeSpan.FromMinutes(120), idle: TimeSpan.Zero, productive: TimeSpan.FromMinutes(30)) };
        // neproductiv = 120 - 30 = 90 > 60

        var fired = AlertEvaluator.Evaluate(rules, today, [], DateTime.UtcNow);

        var a = Assert.Single(fired);
        Assert.Equal(1, a.EmployeeId);
    }

    [Fact]
    public void AgentOffline_Fires()
    {
        var now = DateTime.UtcNow;
        var rules = new[] { new AlertRule { Type = AlertType.AgentOfflineDays, Threshold = 2 } };
        var live = new[] { Live(5, "Mihai", now.AddDays(-3)) };

        var fired = AlertEvaluator.Evaluate(rules, [], live, now);

        Assert.Equal(5, Assert.Single(fired).EmployeeId);
    }

    [Fact]
    public void UnderThreshold_NoAlert()
    {
        var now = DateTime.UtcNow;
        var rules = new[]
        {
            new AlertRule { Type = AlertType.UnproductiveOver, Threshold = 60 },
            new AlertRule { Type = AlertType.IdleOver, Threshold = 60 },
            new AlertRule { Type = AlertType.AgentOfflineDays, Threshold = 2 },
        };
        var today = new[] { Day(1, "Ana", active: TimeSpan.FromMinutes(120), idle: TimeSpan.FromMinutes(30), productive: TimeSpan.FromMinutes(90)) };
        var live = new[] { Live(1, "Ana", now.AddHours(-1)) };

        var fired = AlertEvaluator.Evaluate(rules, today, live, now);

        Assert.Empty(fired);
    }

    [Fact]
    public void DisabledRule_Ignored()
    {
        var rules = new[] { new AlertRule { Type = AlertType.UnproductiveOver, Threshold = 10, Enabled = false } };
        var today = new[] { Day(1, "Ana", TimeSpan.FromHours(2), TimeSpan.Zero, TimeSpan.Zero) };

        Assert.Empty(AlertEvaluator.Evaluate(rules, today, [], DateTime.UtcNow));
    }
}
