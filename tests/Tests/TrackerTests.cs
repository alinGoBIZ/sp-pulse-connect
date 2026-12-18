using Monitorizare.Agent.Tracking;

namespace Monitorizare.Tests;

public class TrackerTests
{
    private class FakeProbe : IWindowProbe
    {
        public (string Process, string Title) Window = ("EXCEL", "Buget.xlsx - Excel");
        public TimeSpan Idle = TimeSpan.Zero;
        public (string Process, string Title) GetForeground() => Window;
        public TimeSpan GetIdleTime() => Idle;
    }

    private static readonly DateTime T0 = new(2026, 12, 16, 8, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Threshold = TimeSpan.FromSeconds(300);

    [Fact]
    public void SameWindow_ExtendsSession()
    {
        var p = new FakeProbe();
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0); t.Tick(T0.AddSeconds(5)); t.Tick(T0.AddSeconds(10));
        p.Window = ("chrome", "CRM - Chrome");
        t.Tick(T0.AddSeconds(15));

        var s = Assert.Single(t.DrainClosed());
        Assert.Equal("EXCEL", s.ProcessName);
        Assert.Equal(T0, s.StartUtc);
        Assert.Equal(T0.AddSeconds(15), s.EndUtc);
        Assert.False(s.IsIdle);
    }

    [Fact]
    public void WindowChange_ClosesSession()
    {
        var p = new FakeProbe();
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0);
        p.Window = ("chrome", "CRM - Chrome");
        t.Tick(T0.AddSeconds(5));
        p.Window = ("EXCEL", "Buget.xlsx - Excel");
        t.Tick(T0.AddSeconds(10));

        var closed = t.DrainClosed();
        Assert.Equal(new[] { "EXCEL", "chrome" }, closed.Select(c => c.ProcessName));
        Assert.Equal(2, closed.Select(c => c.ClientSessionId).Distinct().Count());
    }

    [Fact]
    public void IdleOverThreshold_StartsIdleSession_Backdated()
    {
        var p = new FakeProbe();
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0);
        p.Idle = TimeSpan.FromSeconds(300);
        t.Tick(T0.AddSeconds(400)); // ultima activitate a fost la T0+100
        p.Idle = TimeSpan.Zero;
        t.Tick(T0.AddSeconds(500));

        var closed = t.DrainClosed();
        Assert.Equal(2, closed.Count);
        Assert.Equal(T0.AddSeconds(100), closed[0].EndUtc);
        Assert.True(closed[1].IsIdle);
        Assert.Equal(T0.AddSeconds(100), closed[1].StartUtc);
        Assert.Equal(T0.AddSeconds(500), closed[1].EndUtc);
    }

    [Fact]
    public void IdleUnderThreshold_StaysActive()
    {
        var p = new FakeProbe { Idle = TimeSpan.FromSeconds(120) };
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0); t.Tick(T0.AddSeconds(5));
        Assert.Empty(t.DrainClosed());
        var cut = t.Drain(T0.AddSeconds(5));
        Assert.False(Assert.Single(cut).IsIdle);
    }

    [Fact]
    public void Drain_CutsLongOpenSession_AndContinues()
    {
        var p = new FakeProbe();
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0); t.Tick(T0.AddMinutes(1));

        var first = Assert.Single(t.Drain(T0.AddMinutes(1)));
        Assert.Equal(T0.AddMinutes(1), first.EndUtc);

        t.Tick(T0.AddMinutes(2));
        var second = Assert.Single(t.Drain(T0.AddMinutes(2)));
        Assert.Equal(T0.AddMinutes(1), second.StartUtc);
        Assert.NotEqual(first.ClientSessionId, second.ClientSessionId);
        Assert.Empty(t.Drain(T0.AddMinutes(2))); // nimic nou
    }

    [Fact]
    public void ThresholdChange_AppliesOnNextTick()
    {
        var p = new FakeProbe { Idle = TimeSpan.FromSeconds(90) };
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0);
        t.IdleThreshold = TimeSpan.FromSeconds(60);
        t.Tick(T0.AddSeconds(5));
        Assert.True(t.Drain(T0.AddSeconds(5)).Last().IsIdle);
    }

    [Fact]
    public void ClosedSession_CarriesNoWindowTitle()
    {
        var p = new FakeProbe(); // sonda raportează titlul „Buget.xlsx - Excel”
        var t = new ActivityTracker(p, Threshold);
        t.Tick(T0);
        p.Window = ("chrome", "CRM - Chrome");
        t.Tick(T0.AddSeconds(5));

        var s = Assert.Single(t.DrainClosed());
        Assert.Equal("EXCEL", s.ProcessName);
        Assert.Equal("", s.WindowTitle); // titlul ferestrei nu părăsește dispozitivul
    }
}
