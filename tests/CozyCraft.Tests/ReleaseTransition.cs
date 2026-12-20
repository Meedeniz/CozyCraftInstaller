using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using CozyCraft.Core;

// Verify why newer Minecraft versions are excluded when only the three built-in mods lag.
internal static class ReleaseTransition
{
    const string Meta = "https://meta.fabricmc.net/v2/versions/";
    const string Fabric = "0.21.1";
    const string Game = "26.4";
    const string Latest = "26.4.1";

    static void Check(bool success, string reason)
    {
        if (!success) throw new Exception("Release transition failed: " + reason);
    }

    sealed class Server : HttpMessageHandler
    {
        public readonly Dictionary<string, byte[]> Files = [];
        public readonly Dictionary<string, byte[]> Metadata = [];
        public readonly ConcurrentBag<string> Downloads = [];
        public void Add(string url, object value) => Metadata[url] = JsonSerializer.SerializeToUtf8Bytes(value);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var uri = request.RequestUri!;
            var url = uri.AbsoluteUri;
            if (Files.TryGetValue(url, out var bytes)) Downloads.Add(url);
            else if (!Metadata.TryGetValue(url, out bytes)) throw new Exception("Unexpected fixture request " + url);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }

    static void Releases(Server server)
    {
        string[] games = [Catalog.ReferenceGame, Game, Latest];
        server.Add("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json", new
        {
            latest = new { release = Latest },
            versions = games.Select((id, i) => new { id, type = "release", releaseTime = $"2026-12-0{i+1}T00:00:00Z" })
        });
        server.Add(Meta + "game", games.Select(version => new { version, stable = true }));
        foreach (var game in games)
        {
            server.Add(Meta + "loader/" + game, new[]
            {
                new { loader = new { stable = false, version = "0.22.0" } },
                new { loader = new { stable = true, version = Fabric } }
            });
            server.Add($"{Meta}loader/{game}/{Fabric}/profile/json", new
            {
                id = $"fabric-loader-{Fabric}-{game}", type = "release", inheritsFrom = game,
                mainClass = "net.fabricmc.loader.impl.launch.knot.KnotClient",
                arguments = new { game = Array.Empty<string>(), jvm = Array.Empty<string>() },
                libraries = new[] { new { name = $"net.fabricmc:fabric-loader:{Fabric}", url = "https://maven.fabricmc.net/" } }
            });
        }
    }

    static void Modrinth(Server server, Component component, Artifact pin)
    {
        string project = component.ProjectId;
        var loader = component.Type switch { "mod" => "fabric", "shader" => "iris", _ => "minecraft" };
        var bytes = Integration.Archive(project, 4, false);
        var name = project + Path.GetExtension(pin.FileName);
        var id = "new" + project;
        var url = $"https://cdn.modrinth.com/data/{project}/versions/{id}/{name}";
        server.Files[url] = bytes;
        var future = pin with { VersionId = id, Download = url, FileName = name, Size = bytes.Length,
            Sha512 = Convert.ToHexStringLower(SHA512.HashData(bytes)) };
        object Build(Artifact f, bool newer) => new
        {
            id = f.VersionId, project_id = project, version_number = f.Version, version_type = f.Channel,
            date_published = newer ? "2026-12-03T10:00:00Z" : "2026-12-01T10:00:00Z",
            loaders = new[] { loader }, status = "listed",
            game_versions = newer ? new[] { Game, Latest } : new[] { Catalog.ReferenceGame },
            files = new[] { new { primary = true, hashes = new { sha512 = f.Sha512 },
                filename = f.FileName, size = f.Size, url = f.Download } },
            dependencies = f.Edges.Select(e => new
            {
                project_id = e.ProjectId, dependency_type = e.Incompatible ? "incompatible" : "required",
                version_id = newer && e.VersionId != null ? "new" + e.ProjectId : e.VersionId
            })
        };
        server.Add($"https://api.modrinth.com/v2/project/{project}/version?loaders=%5B%22{loader}%22%5D",
            new[] { Build(pin, false), Build(future, true) });
    }

    public static async Task Run()
    {
        var catalog = Catalog.Load();
        var pinned = Catalog.Read<PackageLock>("pack.lock.json");
        var server = new Server();
        using var http = new HttpClient(server);
        Releases(server);
        foreach (var c in catalog.All.Where(c => c.Provider == "modrinth"))
            Modrinth(server, c, pinned.Files.Single(f => f.ProjectId == c.ProjectId));
        Task<Scan> Scan(Catalog input) => Providers.CheckSources(input, null, default, null, http);
        var result = await Scan(catalog);
        var bundled = catalog.Components.Where(c => c.Policy == "bundled").ToArray();
        Check(result.Current?.Lock.Minecraft == Catalog.ReferenceGame && result.Current.Lock.Fabric == Fabric &&
            result.Reasons.Length == 2 && result.Reasons.All(r => bundled.All(b => r.Contains(b.Name))) &&
            result.LatestMinecraft == Latest && server.Downloads.IsEmpty, "missing bundled support should limit the match");
        // Test a future reviewed catalog only. Do not install the 26.3 JARs on a different game.
        Catalog Future(bool complete) => catalog with { Components = catalog.Components.Select(c =>
            c.Policy != "bundled" ? c : c with { GameVersions = c.ProjectId == "1757481" && !complete
                ? [Catalog.ReferenceGame, Game] : [Catalog.ReferenceGame, Game, Latest] }).ToArray() };
        result = await Scan(Future(false));
        Check(result.Current?.Lock.Minecraft == Game && result.Reasons.Length == 1 &&
            result.Reasons[0].Contains("Weather Glass"), "one unsupported project must block a release");
        result = await Scan(Future(true));
        Check(result.Current?.Lock.Minecraft == Latest && result.Reasons.Length == 0 &&
            result.Current.Lock.Files.Length == 36 && server.Downloads.IsEmpty, "new catalog should unlock latest");
        Console.WriteLine("PASS release selection, three bundled constraints, simulated future catalog and no early downloads");
    }
}
