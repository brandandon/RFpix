// Computer.cs - what this computer is, for the log (Dec 27, 2026): a station's receiver fell behind, and its log
// didn't say what processor it had or how much memory.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace RFpix.Diagnostics;

internal static class Computer
{
    /// <summary>The processor's name, how many logical processors it has, and the memory: one line for the log.</summary>
    public static string Describe()
    {
        long bytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;   // the computer's memory (or a limit set on RFpix)
        var memory = bytes > 0 ? (bytes / (double)(1L << 30)).ToString("0.#", CultureInfo.InvariantCulture) + " GB" : "not known";
        // Linux on ARM often gives no name (GitHub's ARM machines don't): the kind of processor is said instead.
        var name = ProcessorName() ?? $"{RuntimeInformation.ProcessArchitecture} (name not known)";
        return $"Processor: {name}, {Environment.ProcessorCount} logical processors  ·  memory: {memory}";
    }

    private static string? ProcessorName()
    {
        try
        {
            string? name = null;
            if (OperatingSystem.IsWindows())
                name = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0",
                                                         "ProcessorNameString", null) as string;
            else if (OperatingSystem.IsLinux()) name = FromCpuInfo(File.ReadLines("/proc/cpuinfo"));
            else if (OperatingSystem.IsMacOS()) name = MacName();
            return string.IsNullOrWhiteSpace(name) ? null : Regex.Replace(name, @"\s+", " ").Trim();
        }
        catch (Exception) { return null; }   // the log goes on without it
    }

    /// <summary>The name in Linux's /proc/cpuinfo: the processor's ("model name"), or, on a Raspberry Pi, which has
    /// none, the board's ("Model").</summary>
    internal static string? FromCpuInfo(IEnumerable<string> lines)
    {
        string? board = null;
        foreach (var line in lines)
        {
            int colon = line.IndexOf(':');
            if (colon < 0) continue;
            var key = line[..colon].Trim();
            if (key == "model name") return line[(colon + 1)..].Trim();
            if (key == "Model") board = line[(colon + 1)..].Trim();
        }
        return board;
    }

    private static string? MacName()
    {
        var buffer = new byte[256];
        nint length = buffer.Length;
        return sysctlbyname("machdep.cpu.brand_string", buffer, ref length, 0, 0) == 0
            ? System.Text.Encoding.UTF8.GetString(buffer, 0, (int)length).TrimEnd('\0')
            : null;
    }

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern int sysctlbyname(string name, byte[] value, ref nint length, nint newValue, nint newLength);
}
