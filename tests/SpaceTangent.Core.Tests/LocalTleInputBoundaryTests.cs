// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Addons;
using Xunit;

namespace SpaceTangent.Core.Tests;

public sealed class LocalTleInputBoundaryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("st-tle-inputs-");
    private const string First = "1 26997U 01055A   11192.81984987 -.00000038  00000-0  10000-3 0  3699";
    private const string Second = "2 26997  66.0463 303.1838 0007562 261.9351  98.0768 12.80928955448691";
    private string Write(string source)
    {
        string path = Path.Combine(_root.FullName, "witness.tle"); File.WriteAllText(path, source); return path;
    }
    private static string Replace(string line, int start, int length, string value)
    {
        string result = line[..start] + value.PadRight(length) + line[(start + length)..68];
        int sum = result.Sum(c => char.IsAsciiDigit(c) ? c - '0' : c == '-' ? 1 : 0);
        return result + (sum % 10).ToString(CultureInfo.InvariantCulture);
    }

    [Fact]
    public void CommentOnlyDownloadsCannotReplaceAnExistingGroup()
    {
        Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.ValidateGroup(Write("# no records\n\n")));
    }

    [Theory]
    [InlineData("0 NEXT\n")]
    [InlineData("NEXT\n# incomplete download\n")]
    [InlineData("NEXT\nANOTHER\n")]
    public void ACompletePairDoesNotHideAnOrphanNameInADownload(string tail)
    {
        string path = Write($"Working\n{First}\n{Second}\n{tail}");
        Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.ValidateGroup(path));
        Assert.Equal("Working", Assert.Single(LocalTleCatalogue.Load(_root.FullName)).Name);
    }

    [Fact]
    public void PaddedNumbersShareOneOrbitAndResolveOldSceneIds()
    {
        static string Pair(string name, string number) =>
            name + "\n" + Replace(First, 2, 5, number) + "\n" + Replace(Second, 2, 5, number) + "\n";
        string path = Write(Pair("First", "00005") + Pair("Second", "    5") + Pair("Alpha", "A0005"));
        LocalTleCatalogue.ValidateGroup(path);
        var all = LocalTleCatalogue.Load(_root.FullName);
        Assert.Equal(2, all.Count);
        var numeric = Assert.Single(all, s => s.Id == new ObjectId("norad/00005"));
        Assert.Equal("norad/5", numeric.Id.Value);
        Assert.Contains("Second", numeric.Aliases);
        Assert.Contains(all, s => s.Id.Value == "norad/A0005");
        Assert.Equal("norad/0", new ObjectId("norad/00000").Value);
        Assert.Equal("norad/0x", new ObjectId("norad/0x").Value);
        Assert.Equal("hip/00005", new ObjectId("hip/00005").Value);
        Assert.Equal("norad/00005", new FrameId("norad/00005").Value);
    }

    [Theory]
    [InlineData("orphan-second")]
    [InlineData("preceding-first")]
    [InlineData("interrupted-first")]
    [InlineData("final-first")]
    public void MalformedNeighborsReportTheirLineWithoutDiscardingAValidSatellite(string fault)
    {
        string valid = "Working\n" + First + "\n" + Second + "\n";
        string input = fault switch
        {
            "orphan-second" => Second + "\n" + valid,
            "preceding-first" => First + "\n" + valid,
            "interrupted-first" => First + "\nDiscarded name\n" + valid,
            _ => valid + First + "\n"
        };
        Write(input); var warnings = new List<string>();
        Assert.Equal("Working", Assert.Single(LocalTleCatalogue.Load(_root.FullName, warnings.Add)).Name);
        Assert.Contains(warnings, text => text.Contains("line", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UnsupportedNewestElementsFallBackToAnOlderSupportedCandidate()
    {
        string invalid = Replace(Second, 26, 7, "9999999");
        Write("Rejected\n" + First + "\n" + invalid + "\nWorking\n" + First + "\n" + Second + "\n");
        var warnings = new List<string>(); var satellite = Assert.Single(LocalTleCatalogue.Load(_root.FullName, warnings.Add));
        Assert.Equal("Working", satellite.Name); Assert.Contains(warnings, text => text.Contains("Rejected", StringComparison.Ordinal));
        Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.ValidateGroup(Write(First + "\n" + invalid + "\n")));
        Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.Load(_root.FullName));
    }

    [Fact]
    public void OverlongNamesAndExcessiveFileCountsAreRejected()
    {
        Write(new string('x', 121)); Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.Load(_root.FullName));
        Write(""); for (int i = 0; i < 64; i++) File.WriteAllText(Path.Combine(_root.FullName, "extra" + i + ".tle"), "");
        Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.Load(_root.FullName));
    }

    [Fact]
    public void TheRecordBudgetIsEnforcedBeforePublishingAnUnboundedCollection()
    {
        string path = Path.Combine(_root.FullName, "witness.tle");
        using (var output = new StreamWriter(path))
            for (int i = 0; i < 16385; i++)
            {
                string number = (10000 + i).ToString("D5", CultureInfo.InvariantCulture);
                output.WriteLine(Replace(First, 2, 5, number)); output.WriteLine(Replace(Second, 2, 5, number));
            }
        Assert.Throws<InvalidDataException>(() => LocalTleCatalogue.Load(_root.FullName));
    }

    public void Dispose() => _root.Delete(recursive: true);
}
