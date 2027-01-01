using System.Runtime.InteropServices;
using WdiCheck.Core.Api;
using WdiCheck.Core.Matching;

namespace WdiCheck.Core.Reporting;

/// <summary>Where a driver sits in the silicon vendor's own package (infs.json <c>silicon_files</c>).</summary>
/// <param name="Package">The package's direct download.</param>
/// <param name="PackageVersion">The package's own version, not the driver's.</param>
/// <param name="Folder">The folder holding the INF, with backslashes; empty when the INF is at the package's root.</param>
/// <param name="InfFile">The INF's file name.</param>
/// <param name="IsArchive">A zip, which opens as a folder; otherwise an installer that has to be unpacked first.</param>
public sealed record PackageLocation(Uri Package, string? PackageVersion, string Folder, string InfFile, bool IsArchive)
{
    public string PackageFile => Uri.UnescapeDataString(Package.Segments[^1]);
}

public static class SiliconPackages
{
    private static readonly string[] Windows11Folders = ["W11", "WIN11", "WINDOWS11"];

    /// <summary>NDIS68 is Intel's Ethernet pack's folder for Windows 10.</summary>
    private static readonly string[] Windows10Folders = ["NDIS68", "W10", "WIN10", "WINDOWS10"];

    /// <summary>
    /// The entry for this machine. One INF build often sits in several folders (one per Windows version) or in several
    /// packages: the folder named for the running Windows and architecture wins, a Windows Server or other-architecture
    /// folder loses, and otherwise the index's order stands.
    /// </summary>
    public static PackageLocation? For(VersionRef? version, bool windows11, Architecture architecture)
    {
        if (version is null)
            return null;
        return version.SiliconFiles
            .Where(f => DownloadLinks.IsSafe(f.PackageUrl) && !string.IsNullOrWhiteSpace(f.Path))
            .Select((f, i) => (File: f, Order: i, Score: Score(f.Path!, windows11, architecture)))
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Order)
            .Select(x => Location(x.File))
            .FirstOrDefault();
    }

    private static PackageLocation Location(SiliconFile f)
    {
        var parts = Segments(f.Path!);
        var url = new Uri(f.PackageUrl!);
        return new PackageLocation(url, string.IsNullOrWhiteSpace(f.PackageVersion) ? null : f.PackageVersion,
            string.Join('\\', parts[..^1]), parts[^1],
            url.AbsolutePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
    }

    private static string[] Segments(string path) =>
        path.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static int Score(string path, bool windows11, Architecture architecture)
    {
        var score = 0;
        var folders = Segments(path);
        foreach (var raw in folders[..^1])
        {
            var folder = raw.ToUpperInvariant();
            if ((windows11 ? Windows11Folders : Windows10Folders).Contains(folder))
                score += 2;
            else if ((windows11 ? Windows10Folders : Windows11Folders).Contains(folder))
                score -= 1;
            else if (IsServerFolder(folder))
                score -= 2;

            var arch = folder.Contains("ARM64") ? Architecture.Arm64
                : folder.Contains("X64") || folder.Contains("AMD64") ? Architecture.X64
                : folder.Contains("X86") || folder.Contains("WIN32") ? Architecture.X86
                : (Architecture?)null;
            if (arch is not null)
                score += arch == architecture ? 1 : -4;
        }
        return score;
    }

    /// <summary>"WS2025", "WS2022", "W2019", "SERVER2022".</summary>
    private static bool IsServerFolder(string folder) =>
        folder.Contains("SERVER") || (folder.Length is 5 or 6 && folder.StartsWith('W') && folder[^4..].All(char.IsAsciiDigit) && folder[^4] == '2');
}
