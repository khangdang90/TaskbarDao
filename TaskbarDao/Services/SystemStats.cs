namespace TaskbarDao.Services;

using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

public readonly record struct StatsSample(
    double CpuPercent,
    double RamPercent,
    double DownBytesPerSec,
    double UpBytesPerSec,
    long DownBytes); // số byte đã tải kể từ lần đo trước

public sealed class SystemStats
{
    private readonly Dictionary<string, NetworkCounters> _previousNetworkCounters = [];
    private bool _hasPreviousSample;
    private ulong _previousIdle;
    private ulong _previousKernel;
    private ulong _previousUser;
    private long _previousTimestamp;

    public StatsSample Sample()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        var idle = ToUInt64(idleTime);
        var kernel = ToUInt64(kernelTime);
        var user = ToUInt64(userTime);

        var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref memory))
        {
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }

        var ramPercent = memory.TotalPhys == 0
            ? 0
            : (memory.TotalPhys - memory.AvailPhys) * 100.0 / memory.TotalPhys;

        var timestamp = Stopwatch.GetTimestamp();
        var networkCounters = GetNetworkCounters();
        var isFirstSample = !_hasPreviousSample;
        var cpuPercent = 0.0;
        var downBytesPerSec = 0.0;
        var upBytesPerSec = 0.0;
        long downBytes = 0;

        if (!isFirstSample)
        {
            if (idle >= _previousIdle && kernel >= _previousKernel && user >= _previousUser)
            {
                cpuPercent = CpuPercent(
                    idle - _previousIdle,
                    kernel - _previousKernel,
                    user - _previousUser);
            }

            var elapsedSeconds = (timestamp - _previousTimestamp) / (double)Stopwatch.Frequency;
            (downBytes, var upBytes) = GetNetworkDeltas(networkCounters);
            if (elapsedSeconds > 0)
            {
                downBytesPerSec = downBytes / elapsedSeconds;
                upBytesPerSec = upBytes / elapsedSeconds;
            }
        }

        _previousIdle = idle;
        _previousKernel = kernel;
        _previousUser = user;
        _previousTimestamp = timestamp;
        _previousNetworkCounters.Clear();
        foreach (var (id, counters) in networkCounters)
        {
            _previousNetworkCounters[id] = counters;
        }

        _hasPreviousSample = true;
        return new StatsSample(cpuPercent, Math.Clamp(ramPercent, 0, 100), downBytesPerSec, upBytesPerSec, downBytes);
    }

    public static double CpuPercent(ulong idleDelta, ulong kernelDelta, ulong userDelta)
    {
        var total = (double)kernelDelta + userDelta;
        if (total == 0)
        {
            return 0;
        }

        var busy = total - idleDelta;
        return Math.Clamp(busy * 100 / total, 0, 100);
    }

    public static string FormatRate(double bytesPerSec)
    {
        if (double.IsNaN(bytesPerSec) || bytesPerSec < 0 || bytesPerSec < 1024)
        {
            return "0 KB/s";
        }

        if (bytesPerSec < 1024 * 1024)
        {
            return Math.Floor(bytesPerSec / 1024).ToString(CultureInfo.InvariantCulture) + " KB/s";
        }

        return (bytesPerSec / (1024 * 1024)).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s";
    }

    private static Dictionary<string, NetworkCounters> GetNetworkCounters()
    {
        var counters = new Dictionary<string, NetworkCounters>();
        foreach (var networkInterface in NetworkInterface.GetAllNetworkInterfaces())
        {
            try
            {
                if (networkInterface.OperationalStatus != OperationalStatus.Up ||
                    networkInterface.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var hasGateway = networkInterface.GetIPProperties().GatewayAddresses.Any(gateway =>
                    !gateway.Address.Equals(System.Net.IPAddress.Any));
                if (!hasGateway)
                {
                    continue;
                }

                var statistics = networkInterface.GetIPStatistics();
                counters[networkInterface.Id] = new NetworkCounters(
                    statistics.BytesReceived,
                    statistics.BytesSent);
            }
            catch (NetworkInformationException)
            {
                // Bỏ qua giao diện không đọc được.
            }
        }

        return counters;
    }

    private (long Down, long Up) GetNetworkDeltas(Dictionary<string, NetworkCounters> currentCounters)
    {
        long downDelta = 0;
        long upDelta = 0;
        foreach (var (id, current) in currentCounters)
        {
            if (!_previousNetworkCounters.TryGetValue(id, out var previous) ||
                current.BytesReceived < previous.BytesReceived ||
                current.BytesSent < previous.BytesSent)
            {
                continue;
            }

            downDelta += current.BytesReceived - previous.BytesReceived;
            upDelta += current.BytesSent - previous.BytesSent;
        }

        return (downDelta, upDelta);
    }

    private static ulong ToUInt64(FileTime fileTime) =>
        ((ulong)fileTime.HighDateTime << 32) | fileTime.LowDateTime;

    private readonly record struct NetworkCounters(long BytesReceived, long BytesSent);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
