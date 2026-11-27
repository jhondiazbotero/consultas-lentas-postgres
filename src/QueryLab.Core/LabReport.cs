using System.Runtime.InteropServices;

namespace QueryLab.Core;

/// <summary>Row counts of the four tables the cases run on.</summary>
public sealed record ScaleCounts(long Customers, long Products, long Orders, long OrderItems);

/// <summary>The machine the numbers come from, so a reader can judge them.</summary>
public sealed record MachineInfo(string OsDescription, int ProcessorCount, string? CpuModel, long TotalMemoryBytes)
{
    /// <summary>Describes the machine running this process; the CPU model comes from <c>/proc/cpuinfo</c> when it exists.</summary>
    public static MachineInfo Capture()
    {
        var cpuInfo = File.Exists("/proc/cpuinfo") ? ParseCpuModel(File.ReadAllText("/proc/cpuinfo")) : null;
        return new MachineInfo(
            RuntimeInformation.OSDescription,
            Environment.ProcessorCount,
            cpuInfo,
            GC.GetGCMemoryInfo().TotalAvailableMemoryBytes);
    }

    /// <summary>The first <c>model name</c> line of a <c>/proc/cpuinfo</c> text, or null.</summary>
    public static string? ParseCpuModel(string cpuInfo)
    {
        ArgumentNullException.ThrowIfNull(cpuInfo);

        foreach (var line in cpuInfo.Split('\n'))
        {
            var colon = line.IndexOf(':', StringComparison.Ordinal);
            if (colon > 0 && line[..colon].Trim() == "model name")
            {
                var model = line[(colon + 1)..].Trim();
                return model.Length > 0 ? model : null;
            }
        }

        return null;
    }
}

/// <summary>Everything one run of the laboratory produced, ready to be written as JSON or Markdown.</summary>
public sealed record LabReport(
    DateTimeOffset GeneratedAtUtc,
    string PostgresVersion,
    ScaleCounts Scale,
    MachineInfo Machine,
    IReadOnlyList<string> Settings,
    int Warmup,
    int Runs,
    IReadOnlyList<CaseResult> Cases);
