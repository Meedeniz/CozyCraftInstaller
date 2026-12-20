using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

public record Component(string Name, string Type, bool Required, string Provider, string ProjectId,
    string Url, string License, string Author, string Policy, string VersionId, string Version,
    string Sha512, string FileName, string Channel, string[] GameVersions, string Note = "", long Size = 0, string Category = "");

public record Catalog(string PackageVersion, Component[] Components, Component[] Dependencies)
{
    public const string ReferenceGame = "26.3";
    public static bool Supported(string game) =>
        Regex.IsMatch(game, @"\A[1-9][0-9]{1,3}\.(0|[1-9][0-9]{0,3})(?:\.(0|[1-9][0-9]{0,3}))?\z",
            RegexOptions.CultureInvariant) && Version.TryParse(game, out var v) && v >= new Version(26, 3);
    [JsonIgnore] public Component[] All => [.. Components, .. Dependencies];
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    public static T Read<T>(string resource)
    {
        using var stream = typeof(Catalog).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"Missing catalog resource {resource}.");
        return JsonSerializer.Deserialize<T>(stream, Json) ?? throw new InvalidDataException(resource);
    }

    public static Catalog Load()
    {
        var catalog = Read<Catalog>("manifest.json");
        if (catalog.Components.Length != 34 || catalog.Dependencies.Length != 2 || catalog.All.Select(c => c.ProjectId).Distinct().Count() != catalog.All.Length
            || catalog.All.Any(c => !c.GameVersions.Contains(ReferenceGame))
            || catalog.All.Any(c => !c.Required || string.IsNullOrWhiteSpace(c.Category) || string.IsNullOrWhiteSpace(c.License) ||
                 !Regex.IsMatch(c.ProjectId, "^[a-zA-Z0-9]+$") || !Regex.IsMatch(c.Sha512, "^[a-fA-F0-9]{128}$")))
            throw new InvalidDataException("Invalid CozyCraft catalog.");
        return catalog;
    }
}

public record Edge(string ProjectId, string? VersionId = null, bool Incompatible = false);

public record Artifact(string ProjectId, string VersionId, string Version, string Channel, string FileName,
    string Sha512, long Size, string? Download, Edge[] Edges);

public record PackageLock(string PackageVersion, string Minecraft, string Fabric, string ProfileSha256,
    Artifact[] Files)
{
    [JsonIgnore] public bool HasBeta => Files.Any(f => f.Channel == "beta");
    public string Serialize() => JsonSerializer.Serialize(this, Catalog.Json);
    public bool SameFiles(PackageLock? other) => other != null && Minecraft == other.Minecraft &&
        Fabric == other.Fabric && ProfileSha256 == other.ProfileSha256 &&
        Files.Select(f => (f.ProjectId, f.VersionId, f.Sha512))
            .SequenceEqual(other.Files.Select(f => (f.ProjectId, f.VersionId, f.Sha512)));
}

public record Plan(PackageLock Lock, byte[] Profile);

// This display data never becomes an installation candidate or part of the lock.
public record VersionInfo(string VersionId, string Version, string Channel, DateTimeOffset? Published,
    string[] GameVersions)
{
    public string? NewestMinecraft => GameVersions.FirstOrDefault();
}

public record ProjectComparison(VersionInfo? Latest, VersionInfo? Stable, VersionInfo? NewestGame,
    VersionInfo? Compatible, VersionInfo? Bundled, string? Note);

public record Scan(Plan? Current, string[] Reasons, Plan? Pinned)
{
    public string? LatestMinecraft { get; init; }
    public IReadOnlyDictionary<string, ProjectComparison> Comparisons { get; init; }
        = new Dictionary<string, ProjectComparison>();
}

internal record Candidate(Artifact File, string[] Games);

// Search the latest stable options first. Resolve exact dependency pins, incompatibilities
// and transitive dependencies together. An unknown required project needs a policy review.
internal static class Solver
{
    internal static (Artifact[]? Files, string[] Reasons) Resolve(Catalog catalog,
        IDictionary<string, Candidate[]> index, string game, bool beta, PackageLock? pins = null)
    {
        var names = catalog.All.ToDictionary(x => x.ProjectId, x => x.Name);
        var fixedIds = pins?.Files.ToDictionary(x => x.ProjectId, x => x.VersionId);
        var available = index.ToDictionary(p => p.Key, p => p.Value
            .Where(x => x.Games.Contains(game) && (x.File.Channel == "release" || beta && x.File.Channel == "beta")
                && (fixedIds == null || fixedIds.GetValueOrDefault(x.File.ProjectId) == x.File.VersionId))
            .OrderBy(x => x.File.Channel != "release").Select(x => x.File).ToArray());
        var roots = catalog.All.Where(x => x.Required).Select(x => x.ProjectId).ToArray();
        var missing = roots.Where(id => !available.TryGetValue(id, out var a) || a.Length == 0)
            .Select(id => names[id]).ToArray();
        if (missing.Length != 0) return (null, missing);

        Dictionary<string, Artifact> chosen = [];
        string reason = "The dependency constraints conflict.";
        int remaining = 100_000;
        bool Search()
        {
            if (--remaining < 0) throw new InvalidDataException("Too many conflicting dependency choices.");
            var edges = chosen.Values.SelectMany(a => a.Edges.Select(e => (From: a.ProjectId, Edge: e))).ToArray();
            var needs = roots.Concat(edges.Where(x => !x.Edge.Incompatible).Select(x => x.Edge.ProjectId))
                .Distinct().Where(id => !chosen.ContainsKey(id)).ToArray();
            bool Fits(Artifact candidate, Edge edge) =>
                (edge.VersionId == null || edge.VersionId == candidate.VersionId) != edge.Incompatible;
            foreach (var (from, edge) in edges)
                if (chosen.TryGetValue(edge.ProjectId, out var file) && !Fits(file, edge))
                {
                    reason = $"{names[from]} conflicts with {names[edge.ProjectId]} ({file.Version}).";
                    return false;
                }
            if (needs.Length == 0) return true;
            // Smallest domain first. In particular, assign Iris before its many Sodium choices.
            var id = needs.MinBy(x => available.TryGetValue(x, out var a) ? a.Length : 0)!;
            var incoming = edges.Where(x => x.Edge.ProjectId == id).ToArray();
            if (!available.TryGetValue(id, out var pool))
            {
                reason = $"Unreviewed dependency {id} required by {names[incoming.First().From]}.";
                return false;
            }
            var matches = pool.Where(f => incoming.All(x => Fits(f, x.Edge))).ToArray();
            if (matches.Length == 0)
                reason = $"No compatible {names[id]} for {string.Join(", ", incoming.Select(x => names[x.From]))}.";
            foreach (var file in matches)
            {
                chosen.Add(id, file);
                if (Search()) return true;
                chosen.Remove(id);
            }
            return false;
        }
        if (!Search()) return (null, [reason]);
        return (catalog.All.Where(c => chosen.ContainsKey(c.ProjectId)).Select(c => chosen[c.ProjectId]).ToArray(), []);
    }
}
