using WdiCheck.Core.Api;
using WdiCheck.Core.Index;
using WdiCheck.Core.Inventory;
using WdiCheck.Core.Matching;
using WdiCheck.Core.Reporting;
using WdiCheck.Core.Scanning;
using WdiCheck.Core.Versions;

namespace WdiCheck.Core.Tests;

/// <summary>
/// Schema 2.0.0 features: INF-level matching (infs.json), published scheme rules and line data,
/// SMBIOS board keys. Rows are real (2026-09-28 publish); devices are this repo's test PC and
/// a Lenovo Legion Slim 5 16APH8 export.
/// </summary>
public class InfMatchingTests
{
    private static readonly InfRow[] Rows =
    [
        Inf("nvpcf.inf", "32.0.16.1534", [32, 0, 16, 1534], "2026-05-20", "SoftwareDevice", [71], [@"ACPI\NVDA0820"]),
        Inf("nvpcf.inf", "32.0.16.1051", [32, 0, 16, 1051], "2026-06-02", "SoftwareDevice", [71], [@"ACPI\NVDA0820"]),
        Inf("realtekservice.inf", "1.0.1018.0", [1, 0, 1018, 0], "2026-07-14", "SoftwareComponent", [1], [@"SWC\VEN_10EC&SID_0001"]),
        Inf("realtekservice.inf", "1.0.866.0", [1, 0, 866, 0], "2025-03-10", "SoftwareComponent", [1], [@"SWC\VEN_10EC&SID_0001"]),
        Inf("rt640x64.inf", "10.080.50.0407", [10, 80, 50, 407], "2026-04-07", "Net", [87, 88], [@"PCI\VEN_10EC&DEV_8125", @"PCI\VEN_10EC&DEV_8168"]),
        Inf("rt640x64.inf", "10.079.50.1003", [10, 79, 50, 1003], "2025-10-03", "Net", [88], [@"PCI\VEN_10EC&DEV_8125", @"PCI\VEN_10EC&DEV_8168"]),
        Inf("rt25cx21x64.inf", "1125.029.50.0202", [1125, 29, 50, 202], "2026-02-02", "Net", [88], [@"PCI\VEN_10EC&DEV_8125"]),
        Inf("u0399879.inf", "31.0.24002.92", [31, 0, 24002, 92], "2024-01-11", "Display", [3], [@"PCI\VEN_1002&DEV_164E"]),
        Inf("u0393743.inf", "31.0.14070.0", [31, 0, 14070, 0], "2023-11-01", "Display", [3], [@"PCI\VEN_1002&DEV_164E"]),
        Inf("u0403049.inf", "32.0.11002.41", [32, 0, 11002, 41], "2024-05-01", "Display", [3], [@"PCI\VEN_1002&DEV_164E"]),
        Inf("u0199286.inf", "32.0.21043.5001", [32, 0, 21043, 5001], "2026-03-03", "Display", [3], [@"PCI\VEN_1002&DEV_164E"]),
        // Another INF series binding the same ID on the next line: must not become the display driver's target.
        Inf("amdxe.inf", "32.9.0.1", [32, 9, 0, 1], "2026-09-01", "Display", [3], [@"PCI\VEN_1002&DEV_164E"]),
        Inf("realtekapo2.inf", "11.0.6000.833", [11, 0, 6000, 833], "2020-11-16", "SoftwareComponent", [1], [@"SWC\VEN_10EC&AID_0011"]),
        Inf("realtekuapo2.inf", "13.6429.2509.904", [13, 6429, 2509, 904], "2026-08-18", "SoftwareComponent", [1], [@"SWC\VEN_10EC&AID_0011"]),
        // Same file name from an unrelated vendor, binding other hardware: must not match by name alone.
        Inf("netwtw.inf", "99.0.0.1", [99, 0, 0, 1], "2026-01-01", "Net", [], [@"PCI\VEN_8086&DEV_2725"]),
    ];

    private static DeviceMatcher Matcher() =>
        new(Fixtures.Index(), InfIndex.Build(Rows, Fixtures.Artefacts));

    [Fact]
    public void ComponentInfCurrentAtItsOwnNewest()
    {
        // Legion Slim 5: NVIDIA Platform Controllers 32.0.16.1534 was "112 d behind" 616.92 under package matching.
        var pcf = Fixtures.Device("NVIDIA Platform Controllers and Framework", "32.0.16.1534", "NVIDIA", "oem118.inf",
            [@"ACPI\VEN_NVDA&DEV_0820", @"ACPI\NVDA0820"], original: "nvpcf.inf");

        var r = Matcher().Match(pcf);

        Assert.Equal(DriverStatus.Current, r.Status);
        Assert.Equal(MatchConfidence.InfExact, r.Confidence);
        Assert.Equal("nvpcf.inf", r.Inf?.InfName);
        Assert.True(r.Inf!.ByName);
    }

    [Fact]
    public void ComponentInfBehindItsOwnNewest()
    {
        // Legion Slim 5: Realtek Audio Universal Service was compared with an unrelated 1.4.2.55; its INF's newest is 1.0.1018.0.
        var svc = Fixtures.Device("Realtek Audio Universal Service", "1.0.866.0", "Realtek", "oem153.inf",
            [@"SWC\VEN_10EC&SID_0001"], original: "realtekservice.inf", driverDate: "2025-03-10");

        var r = Matcher().Match(svc);

        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.Equal("1.0.1018.0", r.Update?.Raw);
        Assert.Equal(new DateOnly(2026, 7, 14).DayNumber - new DateOnly(2025, 3, 10).DayNumber, r.LagDays);
        Assert.Equal("Realtek Audio", r.Family?.Name);
    }

    [Fact]
    public void NicComparedWithinItsInfAndNotesTheNetAdapterLine()
    {
        var r = Matcher().Match(Fixtures.Rtl8125() with { OriginalInfName = "rt640x64.inf" });

        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.Equal(MatchConfidence.InfExact, r.Confidence);
        Assert.Equal("10.080.50.0407", r.Update?.Raw);
        // rt25cx21x64.inf (1125.x) binds the same chip on another line: not an update target, but worth a note.
        Assert.DoesNotContain(r.Inf!.Releases, x => x.InfName == "rt25cx21x64.inf");
        Assert.Equal("1125.29.50.202", r.ParallelLine?.Version);
    }

    [Fact]
    public void RenamedPerReleaseInfFindsNewestBuildListingTheDevice()
    {
        // AMD names display INFs per release (u0401611.inf is not indexed). Within the u*.inf series, the newest
        // build that lists this device is 32.0.21043.5001, not the family water (AMD's 26.x INFs drop RDNA2).
        var gpu = Fixtures.Device("AMD Radeon(TM) Graphics", "31.0.24002.92", "Advanced Micro Devices, Inc.", "oem41.inf",
            [@"PCI\VEN_1002&DEV_164E&SUBSYS_7D731462&REV_CB"], [@"PCI\VEN_1002&DEV_164E&REV_CB", @"PCI\VEN_1002&DEV_164E"],
            original: "u0401611.inf");
        gpu = gpu with { Class = "Display" };

        var r = Matcher().Match(gpu);

        Assert.False(r.Inf!.ByName);
        Assert.Equal(MatchConfidence.InfExact, r.Confidence);
        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.Equal("32.0.21043.5001", r.Update?.Raw);
        Assert.DoesNotContain(r.Inf.Releases, x => x.InfName == "amdxe.inf");
    }

    [Fact]
    public void WithoutAnInfNameOnlyTheSameLineIsUsed()
    {
        var gpu = Fixtures.Device("AMD Radeon(TM) Graphics", "31.0.24002.92", "Advanced Micro Devices, Inc.", "oem41.inf",
            [@"PCI\VEN_1002&DEV_164E"]) with { Class = "Display" };

        var r = Matcher().Match(gpu);

        Assert.Equal(DriverStatus.Current, r.Status);
        Assert.All(r.Inf!.Releases, x => Assert.Equal(31, x.Version.Major));
    }

    [Fact]
    public void InstalledAliasSpellingIsTheSameBuild()
    {
        // 2.0.x folds Realtek's two DriverVer stamps into one row; 10.080.0407.2026 is an alias of 10.080.50.0407.
        var rows = Rows.Where(r => r.InfName != "rt640x64.inf").Append(new InfRow
        {
            InfName = "rt640x64.inf", DriverVer = "10.080.50.0407", DriverVerNormalised = [10, 80, 50, 407],
            DriverVerAliases = ["10.080.0407.2026"], DriverDate = "2026-04-07", Class = "Net", FamilyIds = [87, 88],
            Hwids = [@"PCI\VEN_10EC&DEV_8125"],
        });
        var matcher = new DeviceMatcher(Fixtures.Index(), InfIndex.Build(rows, Fixtures.Artefacts));

        var r = matcher.Match(Fixtures.Rtl8125("10.80.407.2026") with { OriginalInfName = "rt640x64.inf" });

        Assert.Equal(DriverStatus.Current, r.Status);
        Assert.False(r.IsNewerThanIndex);
        Assert.Equal(MatchConfidence.InfExact, r.Confidence);
    }

    [Theory]
    [InlineData("u0401611.inf", "u.inf")]
    [InlineData("amdwin-u0202607.inf", "amdwin-u.inf")]
    [InlineData(null, null)]
    public void InfSeries(string? name, string? expected) => Assert.Equal(expected, InfIndex.Series(name));

    [Fact]
    public void AnotherOemsInfForTheSameChipIsNotTheTarget()
    {
        // Legion Slim 5: Lenovo's hdxacplv.inf 6.0.9857.1 was compared with MSI's hdxacpmsi.inf 6.0.10007.1 via the shared chip ID.
        var rows = Rows.Append(Inf("hdxacpmsi.inf", "6.0.10007.1", [6, 0, 10007, 1], "2026-06-23", "MEDIA", [1],
            [@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0287"]));
        var matcher = new DeviceMatcher(Fixtures.Index(), InfIndex.Build(rows, Fixtures.Artefacts));
        var audio = Fixtures.Device("Realtek(R) Audio", "6.0.9857.1", "Realtek Semiconductor Corp.", "oem31.inf",
            [@"HDAUDIO\FUNC_01&VEN_10EC&DEV_0287&SUBSYS_17AA3C92&REV_1000"], original: "hdxacplv.inf") with { Class = "MEDIA" };

        Assert.Null(matcher.Match(audio).Inf);
    }

    [Fact]
    public void InfBindingOnlyAClassIdMatchesByName()
    {
        // Legion Slim 5: AMD's HD Audio bus driver amdafd.inf binds only PCI\VEN_1002&CC_0403 and was "not indexed".
        // The same name's 26.20 row is an Extension INF, not this device's driver.
        var rows = Rows
            .Append(Inf("amdafd.inf", "25.30.0.0001", [25, 30, 0, 1], "2025-08-21", "System", [3], [@"PCI\VEN_1002&CC_0403", @"PCI\VEN_1002&CC_040300"]))
            .Append(Inf("amdafd.inf", "26.20.0.0001", [26, 20, 0, 1], "2026-04-14", "Extension", [3], [@"PCI\VEN_1002&CC_0403", @"PCI\VEN_1002&CC_040300"]));
        var matcher = new DeviceMatcher(Fixtures.Index(), InfIndex.Build(rows, Fixtures.Artefacts));
        var bus = Fixtures.Device("High Definition Audio Bus", "25.30.0.1", "AMD", "oem123.inf",
            [@"PCI\VEN_1002&DEV_1640&SUBSYS_382F17AA&REV_00", @"PCI\VEN_1002&DEV_1640&SUBSYS_382F17AA"],
            [@"PCI\VEN_1002&DEV_1640&REV_00", @"PCI\VEN_1002&DEV_1640", @"PCI\VEN_1002&CC_040300", @"PCI\VEN_1002&CC_0403", @"PCI\CC_0403"],
            original: "amdafd.inf") with { Class = "System" };

        var r = matcher.Match(bus);

        Assert.Equal(DriverStatus.Current, r.Status);
        Assert.Equal(MatchConfidence.InfExact, r.Confidence);
        Assert.Equal("25.30.0.0001", r.Inf?.Newest.Row.DriverVer);
        Assert.Equal("AMD Graphics", r.Family?.Name);
    }

    [Fact]
    public void SiblingInfsOnOtherLinesAreNotMixed()
    {
        // realtekapo2 (11.x) and realtekuapo2 (13.x) bind the same SWC ID; the installed INF decides.
        var apo = Fixtures.Device("Realtek Audio Effects Component", "12.108.1090.105", "Realtek", "oem25.inf",
            [@"SWC\VEN_10EC&AID_0011"], original: "realtekuapo2.inf");

        var r = Matcher().Match(apo);

        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.Equal("13.6429.2509.904", r.Update?.Raw);
    }

    [Fact]
    public void SameInfNameInAnotherNumberingSchemeFallsBack()
    {
        // Legion Slim 5: RZ616 Wi-Fi runs Windows Update's mtkwl6ex.inf 25.40.2.579; the index lists the vendor's 3.x builds.
        var rows = Rows.Append(Inf("mtkwl6ex.inf", "3.06.02.1427", [3, 6, 2, 1427], "2026-06-10", "Net", [54], [@"PCI\VEN_14C3&DEV_0616"]));
        var matcher = new DeviceMatcher(Fixtures.Index(), InfIndex.Build(rows, Fixtures.Artefacts));
        var wifi = Fixtures.Device("RZ616 Wi-Fi 6E 160MHz", "25.40.2.579", "MediaTek, Inc.", "oem11.inf",
            [@"PCI\VEN_14C3&DEV_0616&SUBSYS_E0C617AA"], original: "mtkwl6ex.inf");

        var r = matcher.Match(wifi);

        Assert.Null(r.Inf);
        Assert.Equal(DriverStatus.NotIndexed, r.Status);
    }

    [Fact]
    public void YearNumberedBuildComparedWithinItsOwnLine()
    {
        // 2.0.x routes Lenovo's year-numbered MediaTek listings (25.40.2.586) to Wi-Fi 6E as a parallel line.
        var families = new[] { new Family { FamilyId = 54, Name = "MediaTek Wi-Fi 6E", Component = "wlan", Hwids = [@"PCI\VEN_14C3&DEV_0616"] } };
        var water = new[]
        {
            new WaterLevel
            {
                FamilyId = 54, Family = "MediaTek Wi-Fi 6E", Version = "3.6.2.1427", FirstPublished = "2026-06-10",
                Lines = [new VersionLineInfo { Major = 3, WaterLine = true }, new VersionLineInfo { Major = 25, ParallelToWater = true }],
            },
        };
        Artefact A(int id, string v, string d) => new() { ArtefactId = id, Vendor = "lenovo", Kind = "driver", FamilyId = 54, VersionRaw = v, ReleaseDate = d, Url = $"https://example.invalid/{v}.exe" };
        var index = DriverIndex.Build(families, water, [A(1, "3.6.2.1427", "2026-06-10"), A(2, "25.40.2.586", "2026-08-01"), A(3, "25.40.2.579", "2026-05-01")]);
        var wifi = Fixtures.Device("RZ616 Wi-Fi 6E 160MHz", "25.40.2.579", "MediaTek, Inc.", "oem11.inf",
            [@"PCI\VEN_14C3&DEV_0616&SUBSYS_E0C617AA"], [@"PCI\VEN_14C3&DEV_0616"], original: "mtkwl6ex.inf");

        var r = new DeviceMatcher(index, InfIndex.Build(Rows, [])).Match(wifi);

        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.Equal("25.40.2.586", r.Update?.Raw);
        Assert.Equal("3.6.2.1427", r.ParallelLine?.Version);
    }

    [Theory]
    [InlineData(5, 6, true)]
    [InlineData(3, 25, false)]
    [InlineData(10, 1125, false)]
    public void SameSchemeLines(long a, long b, bool expected) =>
        Assert.Equal(expected, new VersionLine(a, 4).IsSameScheme(new VersionLine(b, 4)));

    [Fact]
    public void SameInfNameForOtherHardwareDoesNotMatch()
    {
        var d = Fixtures.Device("Some NIC", "1.0.0.0", "Vendor", "oem9.inf", [@"PCI\VEN_1234&DEV_0001"], original: "netwtw.inf");

        Assert.Equal(DriverStatus.NotIndexed, Matcher().Match(d).Status);
    }

    [Fact]
    public void WithoutInfDataFallsBackToPackageMatching()
    {
        var r = new DeviceMatcher(Fixtures.Index()).Match(Fixtures.Rtl8125() with { OriginalInfName = "rt640x64.inf" });

        Assert.Null(r.Inf);
        Assert.Equal(MatchConfidence.ExactVersion, r.Confidence);
        Assert.Equal("10.080.0525.2026", r.Update?.Raw);
    }

    [Fact]
    public void StrippedIdsIncludeSubsysAndRevFreeForms()
    {
        var ids = Hwid.DeviceIds(Fixtures.Rtl8125());
        Assert.Contains(@"PCI\VEN_10EC&DEV_8125", ids);
        Assert.Contains(@"PCI\VEN_10EC&DEV_8125&CC_020000", ids);
        Assert.DoesNotContain(@"PCI\CC_020000", ids);
        Assert.Equal(@"HDAUDIO\FUNC_01&VEN_10DE&DEV_00A6", Hwid.Strip(@"HDAUDIO\FUNC_01&VEN_10DE&DEV_00A6&SUBSYS_14625130&REV_1001"));
    }

    [Fact]
    public async Task ExportCarriesInfColumns()
    {
        var r = Matcher().Match(Fixtures.Rtl8125() with { OriginalInfName = "rt640x64.inf" });
        using var ms = new MemoryStream();
        await ReportExporter.WriteCsvAsync(ms, [r], TestContext.Current.CancellationToken);
        var text = System.Text.Encoding.UTF8.GetString(ms.ToArray());

        Assert.Contains("original_inf,matched_inf", text);
        Assert.Contains("rt640x64.inf,rt640x64.inf,10.080.50.0407", text);
    }

    private static InfRow Inf(string? name, string ver, long[] norm, string date, string cls, int[] families, string[] hwids) =>
        new()
        {
            InfName = name,
            DriverVer = ver,
            DriverVerNormalised = [.. norm],
            DriverDate = date,
            Class = cls,
            FamilyIds = [.. families],
            Hwids = [.. hwids],
            FirstPublished = date,
        };
}

public class SiliconFilesTests
{
    private const string Pack = "https://downloadmirror.intel.com/935450/Release_31.4.zip";

    // The e2fn.inf row from dtucny/wdi-check#36: one build in two OS folders of Intel's Ethernet pack.
    private const string Row = """
        {"inf_name": "e2fn.inf", "driver_ver": "2.1.5.15", "driver_ver_normalised": [2, 1, 5, 15], "driver_date": "2026-10-01",
         "class": "Net", "family_ids": [88], "artefact_ids": [], "hwids": ["PCI\\VEN_8086&DEV_15F3"], "first_published": "2026-12-20",
         "sources": ["silicon", "vendor"],
         "silicon_files": [
           {"package_url": "https://downloadmirror.intel.com/935450/Release_31.4.zip", "package_version": "31.4",
            "path": "Release_31_4/PRO2500/Winx64/WS2025/e2fn.inf"},
           {"package_url": "https://downloadmirror.intel.com/935450/Release_31.4.zip", "package_version": "31.4",
            "path": "Release_31_4/PRO2500/Winx64/NDIS68/e2fn.inf"},
           {"package_url": "https://downloadmirror.intel.com/935450/Release_31.4.zip", "package_version": "31.4",
            "path": "Release_31_4/PRO2500/Winx64/W11/e2fn.inf"}
         ]}
        """;

    private static InfRow[] Parse(string rows) =>
        [.. System.Text.Json.JsonSerializer.Deserialize($$"""{"schema_version": "2.0.0", "data": [{{rows}}]}""", WdiJsonContext.Default.EnvelopeListInfRow)!.Data];

    private static VersionRef Update(params InfRow[] rows)
    {
        var matcher = new DeviceMatcher(Fixtures.Index(), InfIndex.Build(rows, Fixtures.Artefacts));
        var r = matcher.Match(Fixtures.Device("Intel(R) Ethernet Controller I225-V", "1.1.4.43", "Intel", "oem40.inf", [@"PCI\VEN_8086&DEV_15F3"], original: "e2fn.inf"));
        Assert.Equal(DriverStatus.Behind, r.Status);
        return r.Target!;
    }

    [Theory]
    [InlineData(true, @"Release_31_4\PRO2500\Winx64\W11")]
    [InlineData(false, @"Release_31_4\PRO2500\Winx64\NDIS68")]
    public void PicksTheFolderForTheRunningWindows(bool windows11, string folder)
    {
        var location = SiliconPackages.For(Update(Parse(Row)), windows11, System.Runtime.InteropServices.Architecture.X64)!;

        Assert.Equal(folder, location.Folder);
        Assert.Equal("e2fn.inf", location.InfFile);
        Assert.Equal(Pack, location.Package.AbsoluteUri);
        Assert.Equal("31.4", location.PackageVersion);
        Assert.Equal("Release_31.4.zip", location.PackageFile);
        Assert.True(location.IsArchive);
    }

    [Fact]
    public void PrefersThisArchitectureAndKeepsTheIndexOrderOtherwise()
    {
        InfRow row(params string[] paths) => new()
        {
            InfName = "e2fn.inf", DriverVer = "2.1.5.15", DriverVerNormalised = [2, 1, 5, 15], FamilyIds = [88], Hwids = [@"PCI\VEN_8086&DEV_15F3"],
            SiliconFiles = [.. paths.Select(p => new SiliconFile { PackageUrl = "https://example.invalid/setup.exe", PackageVersion = "1", Path = p })],
        };
        var arm = System.Runtime.InteropServices.Architecture.Arm64;

        Assert.Equal(@"drv\WinArm64\W11", SiliconPackages.For(Update(row("drv/Winx64/W11/e2fn.inf", "drv/WinArm64/W11/e2fn.inf")), true, arm)!.Folder);
        var plain = SiliconPackages.For(Update(row("a/e2fn.inf", "b/e2fn.inf")), true, arm)!;
        Assert.Equal("a", plain.Folder);
        Assert.False(plain.IsArchive);   // an installer: the path only helps after unpacking
        Assert.Equal("", SiliconPackages.For(Update(row("e2fn.inf")), true, arm)!.Folder);
    }

    [Fact]
    public void RowsWithoutTheFieldOrWithUnusableEntriesGiveNothing()
    {
        // Before 2027-01-04 the field is absent; an empty list is the usual value after.
        var absent = Parse("""{"inf_name": "e2fn.inf", "driver_ver": "2.1.5.15", "driver_ver_normalised": [2, 1, 5, 15], "family_ids": [88], "hwids": ["PCI\\VEN_8086&DEV_15F3"]}""");
        var empty = Parse("""{"inf_name": "e2fn.inf", "driver_ver": "2.1.5.15", "driver_ver_normalised": [2, 1, 5, 15], "family_ids": [88], "hwids": ["PCI\\VEN_8086&DEV_15F3"], "silicon_files": []}""");
        var unsafeUrl = Parse("""{"inf_name": "e2fn.inf", "driver_ver": "2.1.5.15", "driver_ver_normalised": [2, 1, 5, 15], "family_ids": [88], "hwids": ["PCI\\VEN_8086&DEV_15F3"], "silicon_files": [{"package_url": "http://example.invalid/p.zip", "package_version": "1", "path": "a/e2fn.inf"}, {"package_url": "https://example.invalid/p.zip", "path": ""}]}""");
        var x64 = System.Runtime.InteropServices.Architecture.X64;

        Assert.Null(absent[0].SiliconFiles);
        Assert.Null(SiliconPackages.For(Update(absent), true, x64));
        Assert.Null(SiliconPackages.For(Update(empty), true, x64));
        Assert.Null(SiliconPackages.For(Update(unsafeUrl), true, x64));
        Assert.Null(SiliconPackages.For(null, true, x64));
    }
}

public class CatalogOnlyInfTests
{
    private const string DtsId = @"SWC\VEN_DTSI&HID_DTSIAPO4XSERVICE";

    // Real infs.json rows (2026-12-31): the newest dtsapo4xservice.inf was seen only in the Windows Update Catalog,
    // so it has sources ["wucatalog"] and no linked package.
    private static InfRow Dts(string ver, long[] norm, string? date, string published, string[] sources, int[] artefacts) => new()
    {
        InfName = "dtsapo4xservice.inf",
        DriverVer = ver,
        DriverVerNormalised = [.. norm],
        DriverDate = date,
        Class = "SoftwareComponent",
        FamilyIds = [1],
        ArtefactIds = [.. artefacts],
        Hwids = [DtsId],
        FirstPublished = published,
        Sources = [.. sources],
    };

    private static DeviceResult Match(params InfRow[] rows)
    {
        var matcher = new DeviceMatcher(Fixtures.Index(), InfIndex.Build(rows, Fixtures.Artefacts));
        return matcher.Match(Fixtures.Device("DTS APO4x Service", "1.6.9.0", "DTS Inc.", "oem12.inf", [DtsId], original: "dtsapo4xservice.inf"));
    }

    [Fact]
    public void ReleaseSeenOnlyInTheCatalogKeepsItsSourceWithoutALinkedPackage()
    {
        var r = Match(
            Dts("1.16.5.0", [1, 16, 5, 0], "2026-02-13", "2026-10-19", ["vendor"], []),
            Dts("1.16.6.0", [1, 16, 6, 0], null, "2026-09-27", ["wucatalog"], []));

        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.Equal("1.16.6.0", r.Update?.Raw);
        Assert.Empty(r.Update!.Artefacts);
        Assert.True(r.UpdateOnlyFromCatalog);

        var link = Assert.Single(DownloadLinks.For(r, "msi"));
        Assert.Equal("wucatalog", link.Vendor);
        Assert.True(link.IsSearch);
        Assert.True(link.IsUpstream);
        Assert.Equal("2026-09-27", link.ReleaseDate);
        Assert.Equal("https://www.catalog.update.microsoft.com/Search.aspx?q=SWC%5CVEN_DTSI%26HID_DTSIAPO4XSERVICE%201.16.6.0", link.Url.AbsoluteUri);
        Assert.True(DownloadLinks.IsSafe(link.Url.AbsoluteUri));
    }

    [Theory]
    [InlineData("vendor")]              // a vendor's package the index couldn't link: not a Catalog-only release
    [InlineData("silicon,wucatalog")]   // the chip maker publishes it too
    [InlineData("")]
    public void OtherSourcesWithoutAPackageAreNotCatalogOnly(string sources)
    {
        var r = Match(Dts("1.16.6.0", [1, 16, 6, 0], null, "2026-09-27", sources.Split(',', StringSplitOptions.RemoveEmptyEntries), []));

        Assert.Equal(DriverStatus.Behind, r.Status);
        Assert.False(r.UpdateOnlyFromCatalog);
        Assert.Empty(DownloadLinks.For(r, "msi"));
    }
}

public class Schema2DataTests
{
    [Theory]
    [InlineData("32.0.15.9186", "591.86")]
    [InlineData("32.0.16.1692", "616.92")]
    public void PublishedNvidiaRuleMatchesBuiltIn(string inf, string marketing)
    {
        var rule = SchemeEquivalence.FromRule(new VersionEquivRule
        {
            Pattern = @"^3\d\.0\.1(\d)\.(\d{2})(\d{2})$", Replace = "$1$2.$3", Flags = "",
        })!;
        Assert.Equal(marketing, rule(inf));
        Assert.Equal(SchemeEquivalence.NvidiaMarketing(inf), rule(inf));
    }

    [Fact]
    public void PublishedRealtekRuleDropsUnmatchedSuffix()
    {
        var rule = SchemeEquivalence.FromRule(new VersionEquivRule { Pattern = @"^(\d{4,5})\.(\d+)[_ ]?UAD", Replace = "6.0.$1.$2", Flags = "i" })!;
        Assert.Equal("6.0.9360.1", rule("9360.1_uad_WHQL_Nahimic"));
        Assert.Null(rule("6.0.9235.1"));
    }

    [Fact]
    public void InvalidPublishedRuleIsIgnored() =>
        Assert.Null(SchemeEquivalence.FromRule(new VersionEquivRule { Pattern = "(unclosed", Replace = "$1" }));

    [Fact]
    public void PublishedRuleOverridesBuiltIn()
    {
        var family = new Family
        {
            FamilyId = 71, Name = "NVIDIA Graphics",
            VersionEquiv = new VersionEquivRule { Pattern = @"^(\d+)\.(\d+)$", Replace = "9.$1.$2" },
        };
        var index = DriverIndex.Build([family], [], []);
        Assert.Equal("9.616.92", index.Families[71].Effective("616.92").Normalised);
    }

    [Fact]
    public void CombinedListingsAreNotComparisonTargets()
    {
        Assert.True(DriverVersion.IsCombined("6.0.9464.1/12.1.6003.5923"));
        Assert.False(DriverVersion.IsCombined("10.80/beta"));
        var family = new Family { FamilyId = 1, Name = "Realtek Audio" };
        var index = DriverIndex.Build([family], [],
            [new Artefact { ArtefactId = 1, Vendor = "lenovo", FamilyId = 1, VersionRaw = "6.0.9464.1/12.1.6003.5923", IsBeta = 0 }]);
        Assert.Empty(index.Families[1].Versions);
    }

    [Fact]
    public void IndexMarkedParallelLineIsNotTreatedAsSuccessor()
    {
        // The index marks AMD's 31.x line as parallel to 32.x, so 32.x is a note, not the update target.
        var water = Fixtures.Water.Select(w => w.FamilyId != 3 ? w : new WaterLevel
        {
            FamilyId = 3, Family = "AMD Graphics", Version = "32.0.31041.1004", FirstPublished = "2026-09-03",
            Lines = [new VersionLineInfo { Major = 32, WaterLine = true }, new VersionLineInfo { Major = 31, ParallelToWater = true }],
        });
        var matcher = new DeviceMatcher(DriverIndex.Build(Fixtures.Families, water, Fixtures.Artefacts));
        var igpu = Fixtures.Device("AMD Radeon(TM) Graphics", "31.0.24002.92", "Advanced Micro Devices, Inc.", "oem41.inf",
            [@"PCI\VEN_1002&DEV_164E&SUBSYS_7D731462&REV_CB"], [@"PCI\VEN_1002&DEV_164E"]);

        var r = matcher.Match(igpu);

        Assert.Equal("31.0.24028.1001", r.Update?.Raw);
        Assert.Equal("32.0.31041.1004", r.ParallelLine?.Version);
    }

    [Theory]
    [InlineData("2026-09-28T04:59:43+00:00", "2026-09-29T01:28:50+00:00", true)]
    [InlineData("2026-09-29T01:28:50+00:00", "2026-09-28T04:59:43+00:00", false)]
    [InlineData("2026-09-29T01:28:50+00:00", "2026-09-29T01:28:50+00:00", false)]
    [InlineData(null, "2026-09-29T01:28:50+00:00", false)]
    public void CachedBoardReportOlderThanIndexIsRechecked(string? report, string? index, bool expected) =>
        Assert.Equal(expected, ScanService.IsOlder(report, index));

    [Theory]
    [InlineData("2.0.0", false)]
    [InlineData("2.3.1", false)]
    [InlineData("3.0.0", true)]
    [InlineData(null, false)]
    public void NewerSchemaMajorIsFlagged(string? version, bool expected) =>
        Assert.Equal(expected, new DataFreshness(null, DateTimeOffset.Now, false, null, true, version).IsNewerSchema);
}

public class SmbiosBoardTests
{
    private static readonly Board[] Boards =
    [
        new() { BoardId = 1, Vendor = "dell", Name = "Dell Pro Laptops Dell Pro 13 Plus PB13250", ProductType = "laptop",
                Smbios = new BoardSmbios { SystemSku = ["0CDB", "0CF3"] } },
        new() { BoardId = 2, Vendor = "hp", Name = "HP Z4 G4 Workstation", VendorProductId = "81c5/hp-z4-g4-workstation", ProductType = "desktop",
                Smbios = new BoardSmbios { BaseboardProduct = ["81C5"] } },
        new() { BoardId = 3, Vendor = "lenovo", Name = "Legion Slim 5 16aph8 (82Y9)", VendorProductId = "82y9", ProductType = "laptop",
                Smbios = new BoardSmbios { SystemProductPrefix = ["82Y9"] } },
        new() { BoardId = 4, Vendor = "msi", Name = "MEG X570 ACE", ProductType = "motherboard",
                Smbios = new BoardSmbios { BaseboardProductContains = ["MS-7C35"] } },
        new() { BoardId = 5, Vendor = "msi", Name = "MEG X570 UNIFY", ProductType = "motherboard",
                Smbios = new BoardSmbios { BaseboardProductContains = ["MS-7C35"] } },
    ];

    [Fact]
    public void DellBySku()
    {
        var id = new SystemIdentity { SystemManufacturer = "Dell Inc.", SystemProductName = "Dell Pro 13 Plus", SystemSku = "0CF3" };
        Assert.Equal(1, BoardMatcher.AutoSelect(BoardMatcher.Rank(id, Boards))?.Board.BoardId);
    }

    [Fact]
    public void LenovoByMtmPrefix()
    {
        // Legion Slim 5: SystemProductName 82Y9, baseboard LNVNB161216.
        var id = new SystemIdentity { SystemManufacturer = "LENOVO", SystemProductName = "82Y9", BaseBoardProduct = "LNVNB161216" };
        Assert.Equal(3, BoardMatcher.AutoSelect(BoardMatcher.Rank(id, Boards))?.Board.BoardId);
    }

    [Fact]
    public void HpByPlatformId()
    {
        var id = new SystemIdentity { SystemManufacturer = "HP", BaseBoardProduct = "81C5" };
        Assert.Equal(2, BoardMatcher.AutoSelect(BoardMatcher.Rank(id, Boards))?.Board.BoardId);
    }

    [Theory]
    [InlineData("MEG X570 UNIFY (MS-7C35)", 5)]
    [InlineData("MEG X570 ACE (MS-7C35)", 4)]
    public void SharedMsiCodeResolvedByName(string product, int expected)
    {
        var id = new SystemIdentity { BaseBoardManufacturer = "Micro-Star International Co., Ltd.", BaseBoardProduct = product };
        Assert.Equal(expected, BoardMatcher.AutoSelect(BoardMatcher.Rank(id, Boards))?.Board.BoardId);
    }

    [Fact]
    public void SharedMsiCodeWithUnknownNameIsNotAutoSelected()
    {
        var id = new SystemIdentity { BaseBoardManufacturer = "Micro-Star International Co., Ltd.", BaseBoardProduct = "MS-7C35" };
        Assert.Null(BoardMatcher.AutoSelect(BoardMatcher.Rank(id, Boards)));
    }
}
