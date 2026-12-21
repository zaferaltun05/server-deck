using ServerDeck.Core.Metrics;
using ServerDeck.Core.Security;
using Xunit;

namespace ServerDeck.Core.Tests;

public sealed class ServerDeckTests
{
    [Fact]
    public void PasswordHasher_EnforcesMinLength10_AndRejectsTampering()
    {
        string hash = PasswordHasher.Hash("StrongPass!2026");
        Assert.StartsWith("pbkdf2-sha256$", hash);
        Assert.True(PasswordHasher.Verify("StrongPass!2026", hash));
        Assert.False(PasswordHasher.Verify("WrongPass!2026", hash));
        Assert.Throws<ArgumentException>(() => PasswordHasher.Hash("short9999"));
    }

    [Fact]
    public void AuthStore_FirstTimeSetupWorksOnceAndPersistsHash()
    {
        string path = Path.Combine(Path.GetTempPath(), $"sd-auth-{Guid.NewGuid():N}.json");
        try
        {
            var store = new AuthStore(path);
            Assert.True(store.NeedsSetup);
            Assert.False(store.VerifyLogin("Anything!1234"));

            Assert.False(store.CompleteFirstTimeSetup("tooShort", out _));
            Assert.True(store.CompleteFirstTimeSetup("MySecureAdmin!2026", out var err));
            Assert.Null(err);
            Assert.False(store.NeedsSetup);
            Assert.False(store.CompleteFirstTimeSetup("SecondAttempt!2026", out _)); // cannot overwrite

            var reloaded = new AuthStore(path);
            Assert.False(reloaded.NeedsSetup);
            Assert.True(reloaded.VerifyLogin("MySecureAdmin!2026"));
            Assert.False(reloaded.VerifyLogin("WrongPassword!2026"));
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void SessionManager_ExpiresAndPrunesSessions()
    {
        var mgr = new SessionManager(TimeSpan.FromMinutes(30));
        var t0 = DateTimeOffset.UtcNow;
        string tok = mgr.CreateSession(t0);

        Assert.True(mgr.Validate(tok, t0.AddMinutes(10)));
        Assert.False(mgr.Validate(tok, t0.AddMinutes(31)));
        Assert.Equal(0, mgr.ActiveCount);

        string tok2 = mgr.CreateSession(t0);
        Assert.Equal(1, mgr.PruneExpired(t0.AddHours(1)));
        Assert.Equal(0, mgr.ActiveCount);
        Assert.False(mgr.Validate(tok2, t0.AddHours(1)));
    }

    [Fact]
    public void MetricsCollector_MeasuresRealPhysicalRamAndValidCpuRange()
    {
        var c = new MetricsCollector(maxHistoryPoints: 10);
        Thread.Sleep(50); // allow OS tick delta
        var snap = c.Sample();

        Assert.True(snap.MemoryTotalMb > 256, "Expected real physical RAM > 256 MB");
        Assert.InRange(snap.MemoryUsedPct, 0.1, 100.0);
        Assert.InRange(snap.CpuUsagePct, 0.0, 100.0);

        for (int i = 0; i < 15; i++) c.Sample();
        Assert.Equal(10, c.GetHistory().Count);
    }

    [Fact]
    public void AlertEvaluator_TriggersCpuRamAndDiskAlerts()
    {
        var alerts = MetricsCollector.EvaluateAlerts(92.5, 88.0, [new("/", 100, 95, 95.0)], new AlertThresholds(85, 85, 90));
        Assert.Equal(3, alerts.Count);
        Assert.Contains(alerts, a => a.Metric == "CPU");
        Assert.Contains(alerts, a => a.Metric == "RAM");
        Assert.Contains(alerts, a => a.Metric == "DISK" && a.Level == "CRITICAL");
    }
}
