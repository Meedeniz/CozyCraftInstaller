using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

public sealed class Providers
{
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        UseCookies = false
    })
    {
        Timeout = TimeSpan.FromSeconds(55),
        MaxResponseContentBufferSize = 32 * 1024 * 1024,
        DefaultRequestHeaders = { { "User-Agent", "CozyCraftInstaller/0.3.0 (Windows; Minecraft Java)" } }
    };
    public static bool NeedsClientCheck(string mc) => !MinecraftSettingsVersion.Known(mc);
    internal static HttpClient Downloads => Client;
    const string Meta = "https://meta.fabricmc.net/v2/versions/";
    const string Mojang = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
    const string Modrinth = "https://api.modrinth.com/v2/project/";

    static async Task<JsonDocument> Json(string url, CancellationToken token, HttpClient? client = null) =>
        JsonDocument.Parse(await (client ?? Client).GetByteArrayAsync(url, token));

    static string Value(JsonElement obj, string key) => obj.GetProperty(key).GetString()
        ?? throw new JsonException("Provider omitted " + key);

    internal sealed record ProjectData(Candidate[] Candidates, VersionInfo[] History, string? Note = null);

    // Mojang release times give the actual ordering, including 1.21.10 vs 1.21.9.
    // A missing or inconsistent latest pointer must not prevent a verified 26.3 install.
    internal static Dictionary<string, int> ReleaseOrder(JsonElement manifest, out string? latest)
    {
        var games = manifest.GetProperty("versions").EnumerateArray()
            .Where(x => Value(x, "type") == "release")
            .OrderByDescending(x => x.TryGetProperty("releaseTime", out var stamp) &&
                stamp.ValueKind == JsonValueKind.String && stamp.TryGetDateTimeOffset(out var date)
                ? date : DateTimeOffset.MinValue)
            .Select(x => Value(x, "id")).Distinct(StringComparer.Ordinal)
            .Select((id, rank) => (id, rank)).ToDictionary(x => x.id, x => x.rank, StringComparer.Ordinal);
        latest = manifest.TryGetProperty("latest", out var pointer) && pointer.ValueKind == JsonValueKind.Object
            && pointer.TryGetProperty("release", out var release) && release.ValueKind == JsonValueKind.String
            && release.GetString() is { } id && games.ContainsKey(id) ? id : null;
        return games;
    }

    internal static ProjectComparison Compare(Component c, ProjectData data, Artifact? selected,
        IReadOnlyDictionary<string, int> order)
    {
        var pin = new VersionInfo(c.VersionId, c.Version, c.Channel,
            data.History.FirstOrDefault(x => x.VersionId == c.VersionId)?.Published,
            c.GameVersions.Where(order.ContainsKey).OrderBy(g => order[g]).ToArray());
        var active = selected == null ? null : selected.VersionId == pin.VersionId ? pin
            : data.History.FirstOrDefault(x => x.VersionId == selected.VersionId);
        var history = data.Note == null ? data.History : [];
        // Backports can be published after builds for a newer Minecraft release.
        // Keep the publication order and the latest supported game distinct.
        return new(history.FirstOrDefault(), history.FirstOrDefault(x => x.Channel == "release"),
            history.MinBy(x => order[x.GameVersions[0]]), active, pin, data.Note);
    }

    internal static async Task<ProjectData> Versions(Component c, IReadOnlyDictionary<string, int> order,
        CancellationToken token, HttpClient? client = null)
    {
        if (c.Provider == "curseforge" && c.Policy == "bundled")
            return new([new(new(c.ProjectId, c.VersionId, c.Version, c.Channel, c.FileName, c.Sha512, c.Size, null,
                c.ProjectId == "1869941" ? [new("YL57xq9U"), new("AP8rDDLS")] : [new("P7dR8mSH")]), c.GameVersions)],
                [], "Bundled CurseForge file. Newer releases were not checked.");
        if (c.Provider != "modrinth" || c.Policy != "auto")
            throw new InvalidDataException($"Automatic downloads are not approved for {c.Name}.");
        string loader = c.Type switch { "mod" => "fabric", "shader" => "iris", "resourcepack" => "minecraft",
            _ => throw new InvalidDataException(c.Name) };
        var url = $"{Modrinth}{c.ProjectId}/version?loaders=%5B%22{loader}%22%5D";
        try
        {
            using var full = await Json(url, token, client);
            return ReadVersions(c, loader, full.RootElement, order);
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is
            JsonException or KeyNotFoundException or FormatException or InvalidOperationException or
            HttpRequestException { StatusCode: null or HttpStatusCode.RequestEntityTooLarge })
        {
            // A large or malformed history may still have usable target metadata.
            // Never retry rate limits, permission errors, cancellations or hash mismatches.
            string supported = JsonSerializer.Serialize(order.OrderBy(p => p.Value)
                .Select(p => p.Key).Where(Catalog.Supported).ToArray());
            using var target = await Json(url + "&game_versions=" + Uri.EscapeDataString(supported), token, client);
            return ReadVersions(c, loader, target.RootElement, order)
                with { Note = "Only supported Minecraft releases could be checked." };
        }
    }

    internal static ProjectData ReadVersions(Component c, string loader, JsonElement versions,
        IReadOnlyDictionary<string, int> order)
    {
        List<Candidate> list = [];
        List<VersionInfo> history = [];
        foreach (var v in versions.EnumerateArray().OrderByDescending(v => v.GetProperty("date_published").GetDateTimeOffset()))
        {
            string id = Value(v,"id"), channel = Value(v,"version_type");
            if (Value(v,"project_id") != c.ProjectId || Value(v,"status") != "listed"
                || channel is not ("release" or "beta") ||
                !v.GetProperty("loaders").EnumerateArray().Any(l => l.GetString() == loader)) continue;
            var games = v.GetProperty("game_versions").EnumerateArray().Select(g => g.GetString())
                .OfType<string>().Where(order.ContainsKey).Distinct().OrderBy(g => order[g]).ToArray();
            if (games.Length == 0) continue;
            history.Add(new(id, Value(v, "version_number"), channel,
                v.GetProperty("date_published").GetDateTimeOffset(), games));
            // The approved 26.3 preset has an Iris 1.12 fix and a specific shader.
            // Newer releases need a matching fix and pass the staged settings checks.
            games = games.Where(g => Catalog.Supported(g) && (g != Catalog.ReferenceGame ||
                (c.Type != "shader" || id == c.VersionId) &&
                (c.ProjectId != "YL57xq9U" || Regex.IsMatch(Value(v,"version_number"), @"(^|\D)1\.12\.")))).ToArray();
            if (games.Length == 0) continue;
            if (c.ProjectId == "P7dR8mSH" && !MeetsFabricApiMinimum(Value(v, "version_number"))) continue;
            if (c.ProjectId == "OsZiaDHq" && !MeetsCreativeCoreMinimum(Value(v, "version_number"))) continue;
            var files = v.GetProperty("files").EnumerateArray().Where(f => f.GetProperty("primary").GetBoolean()).ToArray();
            if (files.Length != 1) continue;
            var file = files[0];
            string hash = Value(file.GetProperty("hashes"), "sha512");
            if (id == c.VersionId && !hash.Equals(c.Sha512, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(c.Name + " no longer matches the reference SHA-512.");
            var deps = v.GetProperty("dependencies").EnumerateArray()
                .Where(e => Value(e,"dependency_type") is "required" or "incompatible")
                .Select(e => new Edge(e.GetProperty("project_id").GetString() ?? "(unidentified)",
                    e.GetProperty("version_id").GetString(), Value(e,"dependency_type") == "incompatible")).ToArray();
            if (deps.Any(x => x.ProjectId == "(unidentified)" && x.Incompatible)) continue;
            // The Polytone Fabric JAR declares Fabric API even when the listing omits it.
            if (c.ProjectId == "3qAYkBMB" && !deps.Any(d => d.ProjectId == "P7dR8mSH" && !d.Incompatible))
                deps = [.. deps, new Edge("P7dR8mSH")];
            if (c.ProjectId == "ZyZknBVG" && !deps.Any(d => d.ProjectId == "3qAYkBMB" && !d.Incompatible))
                deps = [.. deps, new Edge("3qAYkBMB")];
            var a = new Artifact(c.ProjectId, id, Value(v,"version_number"), channel, Value(file,"filename"),
                hash, file.GetProperty("size").GetInt64(), Value(file,"url"), deps);
            list.Add(new(a, games));
        }
        return new(list.ToArray(), history.ToArray(),
            history.Count == 0 ? "No listed release or beta for a released Minecraft version." : null);
    }

    // Cinematic Interactions 0.18.2 requires 0.163.0+26.3. Hands-On Delight
    // and Diegesis raise the shared Fabric API minimum to 0.166.2.
    internal static bool MeetsFabricApiMinimum(string number) =>
        Version.TryParse(number.Split('+')[0], out var version) && version >= new Version(0, 166, 2);

    // ItemPhysic Full 1.8.18 specifies a lower bound in fabric.mod.json
    // that the Modrinth project dependency does not express.
    internal static bool MeetsCreativeCoreMinimum(string number) =>
        Version.TryParse(number.Split('+')[0], out var version) && version >= new Version(2, 14, 22);

    static async Task<Plan> MakePlan(string package, string mc, string fabric, Artifact[] files, CancellationToken token, HttpClient http)
    {
        if (!Regex.IsMatch(fabric, @"^\d+\.\d+\.\d+$")) throw new InvalidDataException("Invalid Fabric version.");
        var profile = await http.GetByteArrayAsync($"{Meta}loader/{mc}/{fabric}/profile/json", token);
        Launcher.ValidateFabric(profile, mc, fabric);
        return new(new(package, mc, fabric, ProfileHash(profile), files), profile);
    }

    internal static string ProfileHash(byte[] profile)
    {
        var json = JsonNode.Parse(profile)!.AsObject();
        json.Remove("time");
        json.Remove("releaseTime");
        return Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(json)));
    }

    public static Task<Scan> Check(Catalog catalog, IProgress<string>? progress, CancellationToken token,
        PackageLock? pinned = null) =>
        CheckSources(catalog, progress, token, pinned, Client);

    internal static async Task<Scan> CheckSources(Catalog catalog, IProgress<string>? progress,
        CancellationToken token, PackageLock? pinned, HttpClient http)
    {
        progress?.Report("Checking official Minecraft releases and Fabric support…");
        using var manifest = await Json(Mojang, token, http);
        var order = ReleaseOrder(manifest.RootElement, out var latest);
        using var games = await Json(Meta + "game", token, http);
        var fabricGames = games.RootElement.EnumerateArray().Where(g => g.GetProperty("stable").GetBoolean())
            .Select(g => Value(g, "version")).ToHashSet();
        var releases = order.Where(p => Catalog.Supported(p.Key)).OrderBy(p => p.Value).Select(p => p.Key).ToArray();
        if (releases.Length == 0) return new(null, ["No supported release in Mojang's manifest."], null);

        ConcurrentDictionary<string, ProjectData> projects = new();
        var all = catalog.All;
        int n = 0;
        await Parallel.ForEachAsync(all, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token },
            async (c, ct) =>
            {
                try
                {
                    projects[c.ProjectId] = await Versions(c, order, ct, http);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                { throw new InvalidDataException($"Could not check {c.Name}. {ex.Message}", ex); }
                progress?.Report($"Checked {Interlocked.Increment(ref n)} of {all.Length}   ·   {c.Name}");
            });

        var index = projects.ToDictionary(p => p.Key, p => p.Value.Candidates);
        List<string> rejected = [];
        var loaderCache = new Dictionary<string, string[]>();
        async Task<string[]> Loaders(string mc)
        {
            if (loaderCache.TryGetValue(mc, out var known)) return known;
            progress?.Report($"Checking Fabric Loader for Minecraft {mc}…");
            using var versions = await Json($"{Meta}loader/{mc}", token, http);
            return loaderCache[mc] = versions.RootElement.EnumerateArray().Select(x => x.GetProperty("loader"))
                .Where(x => x.GetProperty("stable").GetBoolean()).Select(x => Value(x,"version"))
                .Where(x => Version.TryParse(x, out var version) && version >= new Version(0,20,0))
                .OrderByDescending(Version.Parse).ToArray();
        }
        Plan? current = null, locked = null;
        foreach (var mc in releases)
        {
            token.ThrowIfCancellationRequested();
            if (!fabricGames.Contains(mc)) { rejected.Add($"{mc} — no stable Fabric support."); continue; }
            var (files, reasons) = Solver.Resolve(catalog, index, mc, true);
            if (files == null)
            {
                rejected.Add($"{mc} — " + string.Join(", ", reasons));
                continue;
            }
            var loaders = await Loaders(mc);
            if (loaders.Length == 0) { rejected.Add($"{mc} — requires a stable Fabric Loader 0.20.0 or later."); continue; }
            current = await MakePlan(catalog.PackageVersion, mc, loaders[0], files, token, http);
            break;
        }
        if (pinned?.Minecraft == Catalog.ReferenceGame && pinned.PackageVersion == catalog.PackageVersion &&
            order.ContainsKey(pinned.Minecraft) && fabricGames.Contains(pinned.Minecraft) &&
            Solver.Resolve(catalog, index, pinned.Minecraft, true, pinned).Files is { } fixedFiles &&
            (await Loaders(pinned.Minecraft)).Contains(pinned.Fabric))
        {
            var replay = pinned.Minecraft == current?.Lock.Minecraft && pinned.Fabric == current.Lock.Fabric
                ? new Plan(current.Lock with { Files = fixedFiles }, current.Profile)
                : await MakePlan(catalog.PackageVersion, pinned.Minecraft, pinned.Fabric, fixedFiles, token, http);
            if (replay.Lock.ProfileSha256 == pinned.ProfileSha256 && pinned.Files.Length == fixedFiles.Length &&
                fixedFiles.All(f => pinned.Files.Any(p => p.ProjectId == f.ProjectId && p.VersionId == f.VersionId &&
                    p.Sha512 == f.Sha512 && p.FileName == f.FileName))) locked = replay;
        }
        return new(current, rejected.ToArray(), locked)
        {
            LatestMinecraft = latest,
            Comparisons = all.ToDictionary(c => c.ProjectId, c => Compare(c, projects[c.ProjectId],
                current?.Lock.Files.FirstOrDefault(x => x.ProjectId == c.ProjectId), order))
        };
    }
}
