using ServerDeck.Core.Metrics;
using ServerDeck.Core.Security;
using Xunit;

namespace ServerDeck.Core.Tests;

public sealed class ServerDeckTests
{
    [Fact]
    public void PasswordHasher_Pbkdf2RoundTripAndTamperRejection()
    {
        string hash = PasswordHasher.Hash("StrongPass!2026");
        Assert.StartsWith("pbkdf2-sha256$", hash);
        Assert.True(PasswordHasher.Verify("StrongPass!2026", hash));
        Assert.False(PasswordHasher.Verify("WrongPass!2026", hash));
        Assert.Throws<ArgumentException>(() => PasswordHasher.Hash("short"));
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

    [Fact]
    public void MetricsCollector_RingBufferIsMemoryBounded()
    {
        var c = new MetricsCollector(maxHistoryPoints: 10);
        for (int i = 0; i < 14; i++) c.Sample();
        Assert.Equal(10, c.GetHistory().Count);
    }
}
