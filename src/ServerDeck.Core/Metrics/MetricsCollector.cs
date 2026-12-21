using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace ServerDeck.Core.Metrics;

public sealed record DiskUsage(string Mount, double TotalGb, double UsedGb, double UsedPct);
public sealed record ProcessSummary(int Pid, string Name, double MemoryMb);
public sealed record AlertItem(string Metric, string Level, string Message);

public sealed record ServerMetricsSnapshot
{
    public required DateTimeOffset SampledAtUtc { get; init; }
    public required string HostLabel { get; init; }
    public required string OsDescription { get; init; }
    public required string Uptime { get; init; }
    public required int CpuCores { get; init; }
    public required double CpuUsagePct { get; init; }
    public required double MemoryUsedMb { get; init; }
    public required double MemoryTotalMb { get; init; }
    public required double MemoryUsedPct { get; init; }
    public required long NetRxBytes { get; init; }
    public required long NetTxBytes { get; init; }
    public required IReadOnlyList<DiskUsage> Disks { get; init; }
    public required IReadOnlyList<ProcessSummary> TopProcesses { get; init; }
    public required IReadOnlyList<AlertItem> Alerts { get; init; }
}

public sealed record AlertThresholds(double CpuWarnPct = 85, double RamWarnPct = 85, double DiskWarnPct = 90);

public sealed class MetricsCollector
{
    private readonly LinkedList<ServerMetricsSnapshot> _ring = new();
    private readonly int _capacity;
    private readonly object _gate = new();
    private ulong _prevCpuTotal;
    private ulong _prevCpuIdle;
    private bool _hasCpuBaseline;

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME { public uint Low; public uint High; public ulong ToUInt64() => ((ulong)High << 32) | Low; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    public MetricsCollector(int maxHistoryPoints = 120)
    {
        _capacity = Math.Max(10, maxHistoryPoints);
        // Prime CPU delta baseline immediately
        ReadCpuUsagePct();
    }

    public ServerMetricsSnapshot Sample(AlertThresholds? thresholds = null)
    {
        thresholds ??= new AlertThresholds();
        double cpuPct = ReadCpuUsagePct();
        var (memUsedMb, memTotalMb) = ReadMemoryMb();
        double memPct = memTotalMb > 0 ? Math.Round(memUsedMb / memTotalMb * 100.0, 1) : 0;

        var disks = new List<DiskUsage>();
        foreach (var d in DriveInfo.GetDrives())
        {
            if (!d.IsReady || d.DriveType is not (DriveType.Fixed or DriveType.Network)) continue;
            double totalGb = Math.Round(d.TotalSize / 1_073_741_824.0, 1);
            double freeGb = Math.Round(d.AvailableFreeSpace / 1_073_741_824.0, 1);
            double usedGb = Math.Round(Math.Max(0, totalGb - freeGb), 1);
            double pct = totalGb > 0 ? Math.Round(usedGb / totalGb * 100.0, 1) : 0;
            disks.Add(new DiskUsage(d.Name, totalGb, usedGb, pct));
        }

        long rx = 0, tx = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var st = nic.GetIPv4Statistics();
                rx += st.BytesReceived;
                tx += st.BytesSent;
            }
        }
        catch { }

        var procs = new List<ProcessSummary>();
        try
        {
            foreach (var p in Process.GetProcesses())
            {
                try { procs.Add(new ProcessSummary(p.Id, p.ProcessName, Math.Round(p.WorkingSet64 / 1_048_576.0, 1))); }
                catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
        var topProcs = procs.OrderByDescending(p => p.MemoryMb).Take(10).ToList();

        var alerts = EvaluateAlerts(cpuPct, memPct, disks, thresholds);
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);

        var snap = new ServerMetricsSnapshot
        {
            SampledAtUtc = DateTimeOffset.UtcNow,
            HostLabel = "local-node",
            OsDescription = RuntimeInformation.OSDescription,
            Uptime = $"{(int)up.TotalDays}d {up.Hours}h {up.Minutes}m",
            CpuCores = Environment.ProcessorCount,
            CpuUsagePct = cpuPct,
            MemoryUsedMb = Math.Round(memUsedMb, 1),
            MemoryTotalMb = Math.Round(memTotalMb, 1),
            MemoryUsedPct = memPct,
            NetRxBytes = rx,
            NetTxBytes = tx,
            Disks = disks,
            TopProcesses = topProcs,
            Alerts = alerts
        };

        lock (_gate)
        {
            _ring.AddLast(snap);
            while (_ring.Count > _capacity) _ring.RemoveFirst();
        }
        return snap;
    }

    public IReadOnlyList<ServerMetricsSnapshot> GetHistory()
    {
        lock (_gate) return _ring.ToList();
    }

    public static IReadOnlyList<AlertItem> EvaluateAlerts(double cpuPct, double ramPct, IReadOnlyList<DiskUsage> disks, AlertThresholds t)
    {
        var alerts = new List<AlertItem>();
        if (cpuPct >= t.CpuWarnPct)
            alerts.Add(new("CPU", "WARN", $"CPU usage reached {cpuPct:0.#}% (threshold {t.CpuWarnPct}%)."));
        if (ramPct >= t.RamWarnPct)
            alerts.Add(new("RAM", "WARN", $"Memory usage reached {ramPct:0.#}% (threshold {t.RamWarnPct}%)."));
        foreach (var d in disks.Where(x => x.UsedPct >= t.DiskWarnPct))
            alerts.Add(new("DISK", "CRITICAL", $"Volume {d.Mount} is {d.UsedPct:0.#}% full (threshold {t.DiskWarnPct}%)."));
        return alerts;
    }

    public double ReadCpuUsagePct()
    {
        if (OperatingSystem.IsWindows())
        {
            if (GetSystemTimes(out var idleFt, out var kernelFt, out var userFt))
            {
                ulong idle = idleFt.ToUInt64();
                ulong total = kernelFt.ToUInt64() + userFt.ToUInt64();
                lock (_gate)
                {
                    if (!_hasCpuBaseline)
                    {
                        _prevCpuIdle = idle; _prevCpuTotal = total; _hasCpuBaseline = true;
                        return 0.0;
                    }
                    ulong dTotal = total >= _prevCpuTotal ? total - _prevCpuTotal : 0;
                    ulong dIdle = idle >= _prevCpuIdle ? idle - _prevCpuIdle : 0;
                    _prevCpuIdle = idle; _prevCpuTotal = total;
                    if (dTotal > 0)
                        return Math.Round(Math.Clamp((1.0 - (double)dIdle / dTotal) * 100.0, 0.0, 100.0), 1);
                }
            }
            return 0.0;
        }

        if (OperatingSystem.IsLinux() && File.Exists("/proc/stat"))
        {
            try
            {
                string? line = File.ReadLines("/proc/stat").FirstOrDefault();
                if (line is not null && line.StartsWith("cpu ", StringComparison.Ordinal))
                {
                    var nums = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(ulong.Parse).ToArray();
                    ulong idle = nums[3] + (nums.Length > 4 ? nums[4] : 0);
                    ulong total = 0; foreach (var n in nums) total += n;
                    lock (_gate)
                    {
                        if (!_hasCpuBaseline) { _prevCpuIdle = idle; _prevCpuTotal = total; _hasCpuBaseline = true; return 0.0; }
                        ulong dTotal = total >= _prevCpuTotal ? total - _prevCpuTotal : 0;
                        ulong dIdle = idle >= _prevCpuIdle ? idle - _prevCpuIdle : 0;
                        _prevCpuIdle = idle; _prevCpuTotal = total;
                        if (dTotal > 0) return Math.Round(Math.Clamp((1.0 - (double)dIdle / dTotal) * 100.0, 0.0, 100.0), 1);
                    }
                }
            }
            catch { }
        }
        return 0.0;
    }

    public static (double UsedMb, double TotalMb) ReadMemoryMb()
    {
        if (OperatingSystem.IsWindows())
        {
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem) && mem.ullTotalPhys > 0)
            {
                double total = mem.ullTotalPhys / 1_048_576.0;
                double used = (mem.ullTotalPhys - mem.ullAvailPhys) / 1_048_576.0;
                return (Math.Max(0, used), total);
            }
        }

        if (OperatingSystem.IsLinux() && File.Exists("/proc/meminfo"))
        {
            try
            {
                long totalKb = 0, availKb = 0;
                foreach (var line in File.ReadLines("/proc/meminfo"))
                {
                    if (line.StartsWith("MemTotal:", StringComparison.Ordinal)) totalKb = ParseKb(line);
                    else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal)) availKb = ParseKb(line);
                }
                if (totalKb > 0) return ((totalKb - availKb) / 1024.0, totalKb / 1024.0);
            }
            catch { }
        }

        var gc = GC.GetGCMemoryInfo();
        double totalMb = gc.TotalAvailableMemoryBytes / 1_048_576.0;
        double usedMb = Math.Min(totalMb, gc.MemoryLoadBytes / 1_048_576.0);
        return (usedMb, totalMb);
    }

    private static long ParseKb(string line)
    {
        var digits = new string(line.Where(char.IsDigit).ToArray());
        return long.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0;
    }
}
