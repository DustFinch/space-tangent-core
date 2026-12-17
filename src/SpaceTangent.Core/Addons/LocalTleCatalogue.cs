// SPDX-License-Identifier: GPL-2.0-or-later
using System.Text;
using SpaceTangent.Contracts;
using SpaceTangent.Core.Coordinates;
using SpaceTangent.Core.Observing;
using SpaceTangent.Core.Orbits;
using SpaceTangent.Core.Time;

namespace SpaceTangent.Core.Addons;

public sealed class LocalTleSatellite
{
    private readonly Sgp4Orbit _orbit;

    internal LocalTleSatellite(string name, TwoLineElements elements, string[] aliases)
    {
        Name = name;
        Id = new($"norad/{elements.CatalogNumber}");
        _orbit = new(elements);
        Aliases = Array.AsReadOnly(aliases);
    }

    public ObjectId Id { get; }
    public string Name { get; }
    public IReadOnlyList<string> Aliases { get; }
    public JulianInstant Epoch => _orbit.Epoch;
    public bool DeepSpace => _orbit.DeepSpace;
    /// <summary>Returns the Earth-centered state in TEME.</summary>
    public CartesianState? Sample(JulianInstant epoch) => _orbit.TrySample(epoch, out var state) ? state : null;

    /// <summary>
    /// Rotates the TEME state into the world axes through the Earth-fixed frame (<see cref="EarthOrientation.TemeToWorld(JulianInstant, DeltaTModel)"/>),
    /// with the same ΔT model as the Earth and the observer.
    /// </summary>
    public CartesianState? SampleInWorld(JulianInstant epoch, DeltaTModel model = DeltaTModel.MorrisonStephenson2004)
    {
        if (Sample(epoch) is not { } state)
            return null;
        Basis3d teme = EarthOrientation.TemeToWorld(epoch, model);
        return new(teme.Transform(state.PositionKilometers), teme.Transform(state.VelocityKilometersPerSecond));
    }
}

public static class LocalTleCatalogue
{
    private const int MaximumFiles = 64;
    private const int MaximumRecords = 16_384;
    private const int MaximumBytes = 4 * 1024 * 1024;
    private sealed record Entry(string Name, string Group, TwoLineElements Elements);

    public static IReadOnlyList<LocalTleSatellite> Load(string directory, Action<string>? warning = null,
        CancellationToken cancellation = default)
        => LoadSources([directory], warning, cancellation);

    public static IReadOnlyList<LocalTleSatellite> LoadSources(IEnumerable<string> directories,
        Action<string>? warning = null, CancellationToken cancellation = default)
    {
        var entries = new List<Entry>();
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        foreach (string root in directories.Select(Path.GetFullPath).Distinct(comparer))
        {
            if (!AddonDependencies.DirectoryExists(root))
                continue;
            string[] files = [.. AddonDependencies.ListFiles(root, "*.tle"), .. AddonDependencies.ListFiles(root, "*.txt")];
            if (files.Length > MaximumFiles)
                throw new InvalidDataException("A TLE directory may contain at most 64 catalogues.");
            foreach (string path in files.Order(StringComparer.Ordinal))
                AddonDiagnostics.Read(AddonStage.Catalog, path, () =>
                {
                    ReadFile(LocalAddonFiles.Resolve(root, root, path), entries, warning, cancellation);
                    return true;
                });
        }

        var satellites = new List<LocalTleSatellite>();
        foreach (var group in entries.GroupBy(entry => new ObjectId($"norad/{entry.Elements.CatalogNumber}")))
        {
            cancellation.ThrowIfCancellationRequested();
            string[] aliases = group.SelectMany(entry => new[] { entry.Name, entry.Group })
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (var candidate in group.OrderByDescending(entry => entry.Elements.UtcEpoch.Date)
                         .ThenByDescending(entry => entry.Elements.UtcEpoch.NanosecondsSinceMidnight))
            {
                try
                {
                    satellites.Add(new(candidate.Name, candidate.Elements,
                        aliases.Where(alias => !alias.Equals(candidate.Name, StringComparison.OrdinalIgnoreCase)).ToArray()));
                    break;
                }
                catch (ArgumentException error)
                {
                    warning?.Invoke($"{candidate.Group}: {candidate.Name}: {error.Message}");
                }
            }
        }
        if (entries.Count != 0 && satellites.Count == 0)
            throw new InvalidDataException("No supported orbits were found in the TLE directory.");
        return satellites.AsReadOnly();
    }

    /// <summary>Checks a downloaded group before it replaces the existing cache file.</summary>
    public static void ValidateGroup(string path, CancellationToken cancellation = default)
    {
        var entries = new List<Entry>();
        ReadFile(path, entries, message => throw new InvalidDataException(message), cancellation, strictNames: true);
        if (entries.Count == 0)
            throw new InvalidDataException("The response contains no TLE records.");
        foreach (Entry entry in entries)
        {
            cancellation.ThrowIfCancellationRequested();
            try { _ = new Sgp4Orbit(entry.Elements); }
            catch (ArgumentException error) { throw new InvalidDataException(error.Message, error); }
        }
    }

    private static void ReadFile(string path, List<Entry> entries, Action<string>? warning, CancellationToken cancellation,
        bool strictNames = false)
    {
        using FileStream file = AddonDependencies.OpenRead(path, MaximumBytes);
        if (file.Length > MaximumBytes)
            throw new InvalidDataException("A TLE file exceeds 4 MiB.");
        using var reader = new StreamReader(file, new UTF8Encoding(false, true));
        string group = Path.GetFileNameWithoutExtension(path);
        int line = 0, initialCount = entries.Count;
        bool nonempty = false;
        string? name = null, first = null;
        while (reader.ReadLine() is { } raw)
        {
            line++;
            cancellation.ThrowIfCancellationRequested();
            string text = raw.Trim();
            if (text.Length == 0 || text.StartsWith('#'))
                continue;
            nonempty = true;
            if (text.StartsWith("1 ", StringComparison.Ordinal))
            {
                if (first is not null)
                    Report("The preceding TLE is missing its second line.");
                first = text;
                continue;
            }
            if (text.StartsWith("2 ", StringComparison.Ordinal))
            {
                if (first is null)
                    Report("A second line has no matching first line.");
                else
                {
                    try
                    {
                        var elements = TwoLineElements.Parse(first, text);
                        if (entries.Count == MaximumRecords)
                            throw new InvalidDataException("The local TLE catalogues exceed 16,384 records.");
                        entries.Add(new(name ?? $"NORAD {elements.CatalogNumber}", group, elements));
                    }
                    catch (FormatException error) { Report(error.Message); }
                }
                name = first = null;
                continue;
            }
            if (first is not null)
                Report("The preceding TLE is missing its second line.");
            else if (strictNames && name is not null)
                Report("The preceding satellite name has no element lines.");
            first = null;
            name = text.StartsWith("0 ", StringComparison.Ordinal) ? text[2..].Trim() : text;
            if (name.Length > 120)
                throw new InvalidDataException("A TLE name exceeds 120 characters.");
        }
        if (first is not null)
            Report("The final TLE is missing its second line.");
        else if (strictNames && name is not null)
            Report("The final satellite name has no element lines.");
        if (nonempty && entries.Count == initialCount)
            throw new InvalidDataException($"No valid TLE pairs in {Path.GetFileName(path)}.");

        void Report(string issue) => warning?.Invoke($"{Path.GetFileName(path)}:{line}: {issue}");
    }
}
