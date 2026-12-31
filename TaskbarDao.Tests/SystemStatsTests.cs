namespace TaskbarDao.Tests;

using TaskbarDao.Services;
using Xunit;

public sealed class SystemStatsTests
{
    [Fact]
    public void SampleReturnsValidMemoryAndZeroInitialCpuAndNetworkRates()
    {
        var sample = new SystemStats().Sample();

        Assert.InRange(sample.RamPercent, 0, 100);
        Assert.Equal(0, sample.CpuPercent);
        Assert.Equal(0, sample.DownBytesPerSec);
        Assert.Equal(0, sample.UpBytesPerSec);
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(20, 40, 60, 80)]
    [InlineData(100, 100, 0, 0)]
    [InlineData(0, 50, 50, 100)]
    [InlineData(100, 0, 100, 0)]
    [InlineData(0, 0, 100, 100)]
    public void CpuPercentUsesKernelAndUserDeltas(
        ulong idleDelta,
        ulong kernelDelta,
        ulong userDelta,
        double expected)
    {
        Assert.Equal(expected, SystemStats.CpuPercent(idleDelta, kernelDelta, userDelta));
    }

    [Fact]
    public void CpuPercentClampsOutOfRangeValues()
    {
        Assert.Equal(0, SystemStats.CpuPercent(30, 20, 0));
        Assert.Equal(100, SystemStats.CpuPercent(0, 20, 0));
    }

    [Theory]
    [InlineData(0, "0 KB/s")]
    [InlineData(1023, "0 KB/s")]
    [InlineData(1024, "1 KB/s")]
    [InlineData(12 * 1024 + 1023, "12 KB/s")]
    [InlineData(1024 * 1024 - 1, "1023 KB/s")]
    [InlineData(1024 * 1024, "1.0 MB/s")]
    [InlineData(3.4 * 1024 * 1024, "3.4 MB/s")]
    [InlineData(-1, "0 KB/s")]
    [InlineData(double.NaN, "0 KB/s")]
    public void FormatRateFormatsBoundaries(double bytesPerSec, string expected)
    {
        Assert.Equal(expected, SystemStats.FormatRate(bytesPerSec));
    }
}
