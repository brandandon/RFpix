using System.Runtime.InteropServices;
using RFpix.Diagnostics;
using Xunit;

namespace RFpix.Tests;

public class ComputerLogTests
{
    [Fact]
    public void The_log_line_names_the_processor_and_the_memory()
    {
        var line = Computer.Describe();
        Assert.Matches(@"^Processor: .+, \d+ logical processors  ·  memory: \d+(\.\d)? GB$", line);
        // Linux on ARM may give no name; everywhere else one is expected.
        if (!(OperatingSystem.IsLinux() && RuntimeInformation.ProcessArchitecture == Architecture.Arm64))
            Assert.DoesNotContain("name not known", line);
    }

    [Theory]
    [InlineData("processor\t: 0\nmodel name\t: Intel(R) Core(TM) i5-4300U CPU @ 1.90GHz\nflags\t: fpu", "Intel(R) Core(TM) i5-4300U CPU @ 1.90GHz")]
    [InlineData("processor\t: 0\nBogoMIPS\t: 108.00\nModel\t\t: Raspberry Pi 4 Model B Rev 1.4", "Raspberry Pi 4 Model B Rev 1.4")]
    [InlineData("processor\t: 0", null)]
    public void Linux_names_the_processor_or_the_Pi(string cpuinfo, string? expected) =>
        Assert.Equal(expected, Computer.FromCpuInfo(cpuinfo.Split('\n')));
}
