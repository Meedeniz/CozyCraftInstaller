using System.Net;
using System.Text.Json;
using CozyCraft.Core;

internal static class Comparison
{
    private sealed class Feed(HttpStatusCode status, string history, string target) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Requests++;
            var uri = request.RequestUri!;
            var filtered = uri.Query.Contains("game_versions=%5B%2226.4%22%2C%2226.3%22%5D");
            if (uri.Host != "api.modrinth.com" || !uri.Query.Contains("loaders=%5B%22fabric%22%5D") ||
                filtered != (Requests == 2)) throw new Exception("Unexpected project history request.");
            return Task.FromResult(new HttpResponseMessage(filtered ? HttpStatusCode.OK : status)
                { Content = new StringContent(filtered ? target : history) });
        }
    }

    public static void Run()
    {
        static void Check(bool success, string reason)
        {
            if (!success) throw new Exception("Comparison failure: " + reason);
        }
        var catalog = Catalog.Load();
        var mod = catalog.Components.First(c => c.Name == "Sodium");
        var releases = JsonSerializer.SerializeToElement(new
        {
            latest = new { release = "26.4", snapshot = "27.1-snapshot" },
            versions = new[]
            {
                new { id = "1.21.9", type = "release", releaseTime = "2025-09-30T12:00:00Z" },
                new { id = "26.3", type = "release", releaseTime = "2026-09-01T12:00:00Z" },
                new { id = "27.1-snapshot", type = "snapshot", releaseTime = "2026-12-10T12:00:00Z" },
                new { id = "26.4", type = "release", releaseTime = "2026-12-01T12:00:00Z" },
                new { id = "1.21.10", type = "release", releaseTime = "2025-10-07T12:00:00Z" }
            }
        });
        var order = Providers.ReleaseOrder(releases, out var latest);
        Check(latest == "26.4" && order.Count == 4 && order["1.21.10"] < order["1.21.9"] &&
            !order.ContainsKey("27.1-snapshot"), "release timestamps, stable version and snapshot exclusion");
        var broken = JsonSerializer.SerializeToElement(new
            { latest = new { release = "27.1-snapshot" }, versions = releases.GetProperty("versions") });
        Check(Providers.ReleaseOrder(broken, out var missing).ContainsKey("26.3") && missing == null,
            "an inconsistent latest pointer cannot advertise a snapshot or block 26.3");

        object Build(string id, int day, string[] games, string channel = "release", string loader = "fabric",
            string status = "listed", string? sha = null) => new
        {
            id, project_id = mod.ProjectId, version_number = id == mod.VersionId ? mod.Version : id,
            status, version_type = channel, loaders = new[] { loader }, game_versions = games,
            date_published = $"2026-12-{day:D2}T12:00:00Z", dependencies = Array.Empty<object>(),
            files = new[] { new { primary = true, hashes = new { sha512 = sha ?? mod.Sha512 },
                filename = mod.FileName, size = 12345, url = "https://cdn.modrinth.com/fixture.jar" } }
        };
        var pin = Build(mod.VersionId, 1, ["26.3"]);
        var versions = JsonSerializer.SerializeToElement(new[]
        {
            Build("backport", 6, ["1.21.9", "1.21.10"], "beta"), pin,
            Build("future", 3, ["26.4"]), Build("trial", 2, ["26.3"], "beta"),
            Build("alpha", 7, ["26.3"], "alpha"), Build("hidden", 8, ["26.3"], status: "unlisted"),
            Build("snapshot", 9, ["27.1-snapshot"]), Build("other", 10, ["26.3"], loader: "forge")
        });
        var data = Providers.ReadVersions(mod, "fabric", versions, order);
        var sample = new Catalog(catalog.PackageVersion, [mod], []);
        var candidates = new Dictionary<string, Candidate[]> { [mod.ProjectId] = data.Candidates };
        var file = Solver.Resolve(sample, candidates, "26.3", true).Files!.Single();
        var row = Providers.Compare(mod, data, file, order);
        Check(data.History.Length == 4 && data.Candidates.Length == 3 &&
            Solver.Resolve(sample, candidates, "26.4", true).Files?.Single().VersionId == "future" && file.VersionId == mod.VersionId &&
            row.Compatible?.VersionId == file.VersionId && row.Latest?.Version == "backport" &&
            row.Latest.NewestMinecraft == "1.21.10" && row.Stable?.Version == "future" &&
            row.NewestGame?.NewestMinecraft == "26.4", "published, newest supported and selected versions");
        Console.WriteLine("PASS comparison distinguishes backports, Minecraft release order and the 26.3 install");

        var target = JsonSerializer.Serialize(new[] { pin });
        using var fallback = new Feed(HttpStatusCode.OK, "{", target);
        using var http = new HttpClient(fallback);
        var partial = Providers.Versions(mod, order, default, http).GetAwaiter().GetResult();
        var recovered = Providers.Compare(mod, partial, partial.Candidates.Single().File, order);
        Check(fallback.Requests == 2 && recovered.Note != null && recovered.Latest == null &&
            recovered.Stable == null && recovered.NewestGame == null && recovered.Compatible?.VersionId == mod.VersionId,
            "a scoped response cannot establish the latest upload");
        var bundled = catalog.Components.First(c => c.Policy == "bundled");
        var local = Providers.Versions(bundled, order, default, http).GetAwaiter().GetResult();
        var included = Providers.Compare(bundled, local, local.Candidates.Single().File, order);
        Check(fallback.Requests == 2 && included.Latest == null && included.Bundled?.VersionId == bundled.VersionId &&
            included.Compatible?.VersionId == bundled.VersionId, "bundled file has no live version feed");

        var mismatch = JsonSerializer.Serialize(new[] { Build(mod.VersionId, 1, ["26.3"], sha: new string('0', 128)) });
        foreach (var status in new[] { HttpStatusCode.TooManyRequests, HttpStatusCode.Forbidden, HttpStatusCode.OK })
        {
            using var blocked = new Feed(status, mismatch, target);
            using var client = new HttpClient(blocked);
            try
            {
                Providers.Versions(mod, order, default, client).GetAwaiter().GetResult();
                throw new Exception("Unexpected metadata retry.");
            }
            catch (HttpRequestException e) when (e.StatusCode == status && status != HttpStatusCode.OK) { }
            catch (InvalidDataException e) when (status == HttpStatusCode.OK && e.Message.Contains("SHA-512")) { }
            Check(blocked.Requests == 1, "no retry on permission failure, rate limiting or checksum change");
        }
        Console.WriteLine("PASS scoped fallback, bundled metadata, provider restrictions and pinned hashes");
    }
}
