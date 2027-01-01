using WdiCheck.Core.Api;
using WdiCheck.Core.Index;
using WdiCheck.Core.Matching;

namespace WdiCheck.Core.Reporting;

/// <param name="Version">The listing's own (package) version.</param>
/// <param name="Contains">For INF-level targets: "rt640x64.inf 10.080.0407.2026", the driver inside the package.</param>
public sealed record DownloadLink(string Vendor, string Version, string? ReleaseDate, Uri Url, bool IsBoardVendor, bool IsUpstream,
    string? Contains = null, bool IsSearch = false);

public static class DownloadLinks
{
    /// <summary>Upstream sources (not a hardware vendor's support page).</summary>
    private static readonly HashSet<string> UpstreamSources = new(StringComparer.OrdinalIgnoreCase) { "wucatalog", "silicon" };

    /// <summary>Only https links from the index are ever opened.</summary>
    public static bool IsSafe(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps;

    public static bool IsUpstream(string vendor) => UpstreamSources.Contains(vendor);

    /// <summary>Links for a version: this PC's board vendor first, then upstream, then other vendors; newest listing first.</summary>
    public static IReadOnlyList<DownloadLink> For(VersionRef? version, string? boardVendor)
    {
        if (version is null)
            return [];
        return version.Artefacts
            .Where(a => IsSafe(a.Url))
            .OrderByDescending(a => boardVendor is not null && a.Vendor.Equals(boardVendor, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(a => IsUpstream(a.Vendor))
            .ThenByDescending(a => a.ReleaseDate)
            .DistinctBy(a => a.Url)
            .Select(a => new DownloadLink(a.Vendor, a.VersionRaw ?? version.Raw, a.ReleaseDate, new Uri(a.Url!),
                boardVendor is not null && a.Vendor.Equals(boardVendor, StringComparison.OrdinalIgnoreCase), IsUpstream(a.Vendor),
                version.InfName is not null && !string.Equals(a.VersionRaw, version.Raw, StringComparison.OrdinalIgnoreCase)
                    ? $"{version.InfName} {version.Raw}" : null))
            .ToList();
    }

    /// <summary>
    /// Links for a device's update. When the update is known only from the Windows Update Catalog and the index
    /// links no package for it, a Catalog search for this device's hardware ID and the version stands in: it finds
    /// the listing, which is not the same as Windows Update offering it to this machine.
    /// </summary>
    public static IReadOnlyList<DownloadLink> For(DeviceResult r, string? boardVendor)
    {
        var links = For(r.Target, boardVendor);
        if (links.Count > 0 || !r.UpdateOnlyFromCatalog || r.Target is not { } target || CatalogSearchId(r) is not { } id)
            return links;
        var url = new Uri("https://www.catalog.update.microsoft.com/Search.aspx?q=" + Uri.EscapeDataString($"{id} {target.Raw}"));
        return new[] { new DownloadLink("wucatalog", target.Raw, target.FirstPublished?.ToString("yyyy-MM-dd"), url, false, true, IsSearch: true) };
    }

    /// <summary>The ID to search the Catalog by: one the INF release lists and this device reports, else the matched ID.</summary>
    private static string? CatalogSearchId(DeviceResult r)
    {
        if (r.Inf?.Newest.Hwids is { } listed)
        {
            foreach (var id in r.Device.HardwareIds)
            {
                if (listed.Contains(Hwid.Normalise(id)))
                    return id;
            }
        }
        return string.IsNullOrWhiteSpace(r.MatchedId) ? null : r.MatchedId;
    }

    /// <summary>The family's generic driver source (schema 2.0.0 download_hint), when it has a safe URL.</summary>
    public static DownloadHint? Hint(DeviceResult r) =>
        r.Family?.Family.DownloadHint is { } h && IsSafe(h.Url) ? h : null;
}
