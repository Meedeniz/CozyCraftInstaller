using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using CozyCraft.Core;

// Exercise the real staging, download, configuration, rollback and launcher code with
// synthetic archives. The HTTP handler has no network fallback and the launcher is a fixture.
internal static class Integration
{
    private enum Fault { None, Corrupt, Truncate, Disconnect, Cancel }

    private sealed class FixtureServer(Dictionary<string, byte[]> responses) : HttpMessageHandler
    {
        public Fault FaultMode;
        public int Requests;
        public CancellationTokenSource Cancellation { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var bytes = responses[request.RequestUri!.AbsoluteUri];
            Interlocked.Increment(ref Requests);
            switch (FaultMode)
            {
                case Fault.Corrupt: bytes = [.. bytes.AsSpan(0, bytes.Length - 1), (byte)(bytes[^1] ^ 1)]; break;
                case Fault.Truncate: bytes = bytes[..(bytes.Length / 2)]; break;
                case Fault.Disconnect: throw new HttpRequestException("Simulated connection loss.");
                case Fault.Cancel: Cancellation.Cancel(); token.ThrowIfCancellationRequested(); break;
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }

    internal static byte[] Archive(string projectId, int revision, bool unsafeEntry)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            void Entry(string path, string value = "{}")
            {
                using var writer = new StreamWriter(zip.CreateEntry(path).Open());
                writer.Write(value);
            }
            if (unsafeEntry) Entry("../escaped.txt");
            var id = projectId switch
            {
                "AANobbMI" => "sodium", "3qAYkBMB" => "polytone",
                "YL57xq9U" => "iris", "1IjD5062" => "continuity", "AP8rDDLS" => "hmi_animations",
                "P7dR8mSH" => "fabric-api", "4q8UOK1d" => "subtle_effects", _ => "fixture_" + projectId.ToLowerInvariant()
            };
            if (projectId is "405SacPR" or "50dA9Sha" or "uBBepXuH" or "ZyZknBVG")
            {
                Entry("pack.mcmeta", """{"pack":{}}""");
                if (projectId == "uBBepXuH")
                {
                    Entry("assets/minecraft/textures/item/diamond.png");
                    Entry("assets/minecraft/textures/item/diamond.png.mcmeta", """{"animation":{}}""");
                }
                if (projectId == "ZyZknBVG") Entry("assets/minecraft/polytone/test.json");
            }
            else if (projectId == "3qAYkBMB")
                Entry("fabric.mod.json", """{"schemaVersion":1,"id":"polytone","version":"26.3-6.9.1","depends":{"minecraft":"26.3","fabric-api":"*"}}""");
            else if (projectId == "HVnmMxH1")
            {
                Entry("shaders/lang/en_US.lang", "value.HELD_LIGHTING_MODE.2=Normal");
                Entry("shaders/shaders.properties", "screen=HELD_LIGHTING_MODE");
            }
            else Entry("fabric.mod.json", JsonSerializer.Serialize(new { schemaVersion = 1, id, version = id switch { "iris" => "1.12.3", "fabric-api" => "0.170.0+26.3", _ => $"1.0.{revision}" }, revision }));
            switch (id)
            {
                case "iris": Entry("net/irisshaders/iris/config/IrisConfig.class"); break;
                case "continuity":
                    Entry("resourcepacks/default/pack.mcmeta");
                    Entry("resourcepacks/glass_pane_culling_fix/pack.mcmeta");
                    break;
                case "hmi_animations":
                    Entry("resourcepacks/pack_test/pack.mcmeta");
                    Entry("com/holdmylua/source/config/HmiConfig.class");
                    break;
                case "subtle_effects": Entry("resourcepacks/biome_color_water_particles/pack.mcmeta"); break;
            }
        }
        return buffer.ToArray();
    }

    private static void Assert(bool condition, string description)
    {
        if (!condition) throw new Exception($"Integration failure: {description}");
    }

    private static async Task<Exception> ExpectFailure(Func<Task> action, string test)
    {
        try { await action(); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or InvalidDataException
                                      or HttpRequestException or OperationCanceledException)
        {
            Console.WriteLine($"PASS {test} rejected: {ex.Message}");
            return ex;
        }
        throw new Exception($"Expected installer to reject {test}.");
    }

    private static string[] Snapshot(string dir) =>
        Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Order()
            .Select(f => $"{Path.GetRelativePath(dir, f)} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))}")
            .ToArray();

    public static async Task Run()
    {
        var temp = Directory.CreateTempSubdirectory("CozyCraft.Tests-");
        try { await RunIn(temp.FullName); }
        finally { temp.Delete(true); }
    }

    private static async Task RunIn(string temp)
    {
        var root = Directory.CreateDirectory(Path.Combine(temp, "Launcher")).FullName;
        string Write(string path, string value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, value);
            return path;
        }
        const string foreign = """{"name":"Personal","icon":"Grass","type":"custom","lastVersionId":"26.2"}""";
        var profiles = Write(Path.Combine(root, "launcher_profiles.json"),
            """{"profiles":{"mine":""" + foreign + """},"settings":{"keepMe":true}}""");
        string[] globals = ["saves/Alpine/level.dat", "mods/mine.jar", "config/local.json", "options.txt"];
        foreach (var global in globals) Write(Path.Combine(root, global), global);

        var source = Catalog.Load();
        var pinned = Catalog.Read<PackageLock>("pack.lock.json");
        var game = pinned.Minecraft;
        var loader = pinned.Fabric;
        var dir = Path.Combine(root, "CozyCraft", "instances", game);
        var profile = JsonSerializer.SerializeToUtf8Bytes(new
        {
            id = $"fabric-loader-{loader}-{game}", type = "release", inheritsFrom = game,
            mainClass = "net.fabricmc.loader.impl.launch.knot.KnotClient",
            arguments = new { game = Array.Empty<string>(), jvm = Array.Empty<string>() },
            libraries = new[] { new { name = $"net.fabricmc:fabric-loader:{loader}", url = "https://maven.fabricmc.net/" } }
        });
        Dictionary<string, byte[]> responses = [];
        using var server = new FixtureServer(responses);
        using var cancellation = server.Cancellation;
        using var http = new HttpClient(server);

        (Catalog, Plan) Fixture(int revision, bool unsafeEntry = false)
        {
            var files = pinned.Files.Select(f =>
            {
                if (f.Download is null) return f; // Exercise the real embedded resources.
                var bytes = Archive(f.ProjectId, revision, unsafeEntry && f.ProjectId == "AANobbMI");
                responses[new Uri(f.Download).AbsoluteUri] = bytes;
                return f with { Sha512 = Convert.ToHexStringLower(SHA512.HashData(bytes)), Size = bytes.Length };
            }).ToArray();
            Component Pin(Component c) => c with { Sha512 = files.Single(f => f.ProjectId == c.ProjectId).Sha512 };
            var catalog = source with { Components = source.Components.Select(Pin).ToArray(),
                                        Dependencies = source.Dependencies.Select(Pin).ToArray() };
            return (catalog, new Plan(pinned with { ProfileSha256 = Providers.ProfileHash(profile), Files = files }, profile));
        }

        var (catalog, plan) = Fixture(0);
        Task Install(bool accepted = true, CancellationToken token = default) =>
            Installer.Install(root, catalog, plan, accepted, null, token, http);
        if (pinned.HasBeta) await ExpectFailure(() => Install(false), "missing beta consent");
        Assert(server.Requests == 0 && !Directory.Exists(dir), "beta consent must precede downloads");
        var original = plan;
        var import = plan.Lock.Files.First(f => f.Download is null);
        var denied = import with { Download = $"https://cdn.modrinth.com/data/{import.ProjectId}/versions/{import.VersionId}/test.jar" };
        plan = plan with { Lock = plan.Lock with { Files = plan.Lock.Files.Select(f => f == import ? denied : f).ToArray() } };
        await ExpectFailure(() => Install(), "network substitution for a bundled dependency");
        Assert(server.Requests == 0 && !Directory.Exists(dir), "denied download must not reach HTTP");
        var wrongHash = new string('0', 128);
        plan = original with { Lock = original.Lock with { Files = original.Lock.Files.Select(f =>
            f == import ? f with { Sha512 = wrongHash } : f).ToArray() } };
        var goodCatalog = catalog;
        catalog = catalog with { Components = catalog.Components.Select(c =>
            c.ProjectId == import.ProjectId ? c with { Sha512 = wrongHash } : c).ToArray() };
        await ExpectFailure(() => Install(), "incorrect embedded JAR digest");
        Assert(server.Requests == 0 && !Directory.Exists(dir), "corrupt bundled file must halt before staging");
        catalog = goodCatalog;
        plan = original;
        await Install();
        Assert(server.Requests == 33 && plan.Lock.Files.Where(f => f.Download == null)
            .All(f => Installer.Matches(Path.Combine(dir, "mods", f.FileName), f)), "33 downloads and three verified built-ins");
        Assert(File.ReadAllText(Path.Combine(dir, Bundle.NoticesFile)) == Bundle.Notices, "license notices installed");
        Console.WriteLine("PASS clean installation, no global mods or Downloads imports, 33 remote and 3 embedded files");
        Assert(server.Requests == responses.Count, "only approved downloads should reach HTTP");
        Assert(Directory.GetFiles(Path.Combine(dir, "mods"), "*.jar").Length ==
               pinned.Files.Count(f => f.FileName.EndsWith(".jar")), "all required mods installed");
        var world = Write(Path.Combine(dir, "saves/Cozy World/level.dat"), "unchanged world");
        var extra = Write(Path.Combine(dir, "config/player.json"), """{"custom":true}""");
        var options = Path.Combine(dir, "options.txt");
        void CheckStartup()
        {
            var lines = File.ReadAllLines(options);
            foreach (var expected in new[] { "fullscreen:true", "exclusiveFullscreen:false", "onboardAccessibility:false" })
            {
                var prefix = expected.Split(':')[0] + ":";
                Assert(lines.Where(s => s.StartsWith(prefix, StringComparison.Ordinal)).SequenceEqual([expected]),
                    $"one setting for {expected}");
            }
        }
        CheckStartup();
        Console.WriteLine("PASS clean profile requests borderless fullscreen and skips Narrator onboarding");
        File.AppendAllText(options, "renderDistance:23\n");
        var downloads = server.Requests;
        var cleanList = File.ReadAllText(profiles);
        var key = $"cozycraft-{game}";
        Assert((string?)JsonNode.Parse(cleanList)!["profiles"]![key]!["icon"] == "Furnace_On",
            "new installation uses the lit furnace");

        // Simulate 0.1.3 after the game saved windowed mode and an existing accessibility preference.
        var oldOptions = File.ReadAllText(options).Replace("fullscreen:true", "fullscreen:false")
            .Replace("exclusiveFullscreen:false", "exclusiveFullscreen:true")
            .Replace("onboardAccessibility:false", "onboardAccessibility:true") +
            "fullscreen:false\nnarrator:2\nnarratorHotkey:false\nstartedCleanly:false\nfullscreenResolution:1920x1080@60:24\n";
        File.WriteAllText(options, oldOptions);
        File.WriteAllText(Path.Combine(dir, "cozycraft.lock.json"),
            (plan.Lock with { PackageVersion = "0.1.3" }).Serialize());
        await Install();
        CheckStartup();
        var updatedOptions = File.ReadAllLines(options);
        Assert(updatedOptions.Contains("narrator:2") && updatedOptions.Contains("narratorHotkey:false") &&
            updatedOptions.Contains("startedCleanly:false") && updatedOptions.Contains("fullscreenResolution:1920x1080@60:24") &&
            updatedOptions.Contains("renderDistance:23"), "preserve narrator, crash recovery and unrelated options");
        Assert(Directory.EnumerateFiles(Path.Combine(root, "CozyCraft", "backups"), "options.txt",
            SearchOption.AllDirectories).Any(p => File.ReadAllText(p) == oldOptions), "previous options backed up");
        await Install();
        CheckStartup();
        Assert(File.ReadAllLines(options).SequenceEqual(updatedOptions) && server.Requests == downloads &&
            File.ReadAllText(world) == "unchanged world" && File.ReadAllText(profiles) == cleanList,
            "repeat startup preset is stable and requires no new downloads");
        Console.WriteLine("PASS 0.1.3 upgrade fixes window and onboarding settings, preserving narrator, backup and world");

        // Simulate the earlier profile and its lock without disturbing the other installation.
        File.WriteAllText(profiles, cleanList.Replace("\"Furnace_On\"", "\"Furnace\""));
        File.WriteAllText(Path.Combine(dir, "cozycraft.lock.json"),
            (plan.Lock with { PackageVersion = "0.1.1" }).Serialize());
        await Install();
        Assert(File.ReadAllText(profiles) == cleanList, "upgrade restores lit icon in the same profile");
        Assert(Installer.Matches(Path.Combine(dir, "mods", pinned.Files.Single(f => f.ProjectId == "dtWC90iB").FileName),
            plan.Lock.Files.Single(f => f.ProjectId == "dtWC90iB")), "Macaw's Furniture retained after update");
        Console.WriteLine("PASS 0.1.1 upgrade from Furnace to Furnace_On, same profile and Macaw's Furniture retained");
        Assert(server.Requests == downloads, "reuse previously verified files on reinstall");
        // A 0.1.2 installation already has the required libraries and lacks only ItemPhysic Full.
        var physics = plan.Lock.Files.Single(f => f.ProjectId == "aT8BzaOj");
        var physicsPath = Path.Combine(dir, "mods", physics.FileName);
        var previous = plan.Lock with { PackageVersion = "0.1.2",
            Files = plan.Lock.Files.Where(f => f != physics).ToArray() };
        File.Delete(physicsPath);
        File.WriteAllText(Path.Combine(dir, "cozycraft.lock.json"), previous.Serialize());
        await Install();
        Assert(server.Requests == downloads + 1 && Installer.Matches(physicsPath, physics) &&
            File.ReadAllText(profiles) == cleanList && File.ReadAllText(world) == "unchanged world",
            "only ItemPhysic Full downloaded during upgrade");
        await Install();
        Assert(server.Requests == downloads + 1 && Directory.GetFiles(Path.Combine(dir, "mods"), "ItemPhysic*.jar").Length == 1,
            "ItemPhysic is reused without duplication");
        Console.WriteLine("PASS 0.1.2 upgrade adds only ItemPhysic Full, preserving the existing profile and save");
        // Upgrade a 0.1.0-style profile. Only the recorded old JAR may be retired.
        var oldBytes = Archive("vXV0SE04", 0, false);
        var retired = new Artifact("vXV0SE04", "UXNAkaIS", "1.5.0+26.3-fabric", "release",
            "handson_vanilla-fabric-26.3-1.5.0.jar", Convert.ToHexStringLower(SHA512.HashData(oldBytes)),
            oldBytes.Length, "https://cdn.modrinth.com/fixture", []);
        var cinematic = pinned.Files.Single(f => f.ProjectId == "1743441");
        var oldLock = plan.Lock with { PackageVersion = "0.1.0",
            Files = plan.Lock.Files.Select(f => f.ProjectId == cinematic.ProjectId ? retired : f).ToArray() };
        string modDir = Path.Combine(dir, "mods");
        var retiredPath = Path.Combine(modDir, retired.FileName);
        var newPath = Path.Combine(modDir, cinematic.FileName);
        File.Delete(newPath);
        File.WriteAllBytes(retiredPath, oldBytes);
        File.WriteAllText(Path.Combine(dir,"cozycraft.lock.json"), oldLock.Serialize());
        await Install();
        Assert(!File.Exists(retiredPath) && Installer.Matches(newPath, cinematic) &&
            Directory.EnumerateFiles(Path.Combine(root,"CozyCraft","backups"), retired.FileName,
                SearchOption.AllDirectories).Any(p => Installer.Matches(p, retired)), "retired JAR backed up on upgrade");
        Console.WriteLine("PASS 0.1.0 migration to Cinematic Interactions with old mod backed up");
        var list = JsonNode.Parse(File.ReadAllText(profiles))!;
        var records = list["profiles"]!.AsObject();
        var profileEntry = records[$"cozycraft-{game}"]!;
        Assert(records.Count == 2 && (string?)profileEntry["icon"] == "Furnace_On"
            && (string?)profileEntry["name"] == $"CozyCraft {game}" && (string?)profileEntry["gameDir"] == dir
            && (string?)profileEntry["lastVersionId"] == $"cozycraft-fabric-loader-{loader}-{game}",
            "lit furnace profile fields and duplicate prevention");
        Assert(File.ReadAllText(profiles).Contains(foreign) && (bool)list["settings"]!["keepMe"]!,
            "other launcher profiles and settings");
        Assert(File.ReadAllText(world) == "unchanged world" && File.ReadAllText(options).Contains("renderDistance:23")
            && File.ReadAllText(extra) == """{"custom":true}""",
            "existing CozyCraft save and preferences");
        var packs = JsonSerializer.Deserialize<string[]>(File.ReadLines(options)
            .Single(l => l.StartsWith("resourcePacks:"))["resourcePacks:".Length..]);
        var shader = pinned.Files.Single(f => f.ProjectId == "HVnmMxH1").FileName;
        Assert(packs!.SequenceEqual(["vanilla", "continuity:default", "continuity:glass_pane_culling_fix",
            "file/" + pinned.Files.Single(f => f.ProjectId == "uBBepXuH").FileName,
            "file/" + pinned.Files.Single(f => f.ProjectId == "405SacPR").FileName,
            "file/" + pinned.Files.Single(f => f.ProjectId == "50dA9Sha").FileName,
            "subtle_effects:biome_color_water_particles", "holdmyitems:pack_test",
            "file/" + pinned.Files.Single(f => f.ProjectId == "ZyZknBVG").FileName]), "pack selection and priority");
        var iris = File.ReadAllLines(Path.Combine(dir, "config/iris.properties"));
        Assert(iris.Contains("enableShaders=true") && iris.Contains("shaderPack=" + shader)
            && File.ReadAllLines(Path.Combine(dir, "shaderpacks", shader + ".txt")).Contains("HELD_LIGHTING_MODE=2")
            && (bool)JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "config/holdmyitems.json")))!["blocksAs3D"]!,
            "Iris selection, handheld lighting and 3D blocks");
        Console.WriteLine("PASS isolated install, pack settings, reinstall, Furnace profile, world preservation");

        var additions = plan.Lock.Files.Where(f => f.ProjectId is "uBBepXuH" or "ZyZknBVG" or "3qAYkBMB").ToArray();
        foreach (var f in additions)
            File.Delete(Path.Combine(dir, f.ProjectId == "3qAYkBMB" ? "mods" : "resourcepacks", f.FileName));
        var legacy = plan.Lock with { PackageVersion = "0.2.0", Files = plan.Lock.Files.Except(additions).ToArray() };
        File.WriteAllText(Path.Combine(dir, "cozycraft.lock.json"), legacy.Serialize());
        var previousPacks = packs!.Where(p => !additions.Any(a => p == "file/" + a.FileName)).ToArray();
        File.WriteAllLines(options, File.ReadAllLines(options).Select(s => s.StartsWith("resourcePacks:")
            ? "resourcePacks:" + JsonSerializer.Serialize(previousPacks) : s));
        int priorRequests = server.Requests;
        await Install();
        await Install();
        var finalPacks = File.ReadLines(options).Single(l => l.StartsWith("resourcePacks:"));
        Assert(server.Requests == priorRequests + 3 && finalPacks == "resourcePacks:" + JsonSerializer.Serialize(packs)
            && File.ReadAllText(world) == "unchanged world" && File.ReadAllText(profiles) == cleanList,
            "upgrade from 0.2.0 downloads three new items once and restores the requested pack priority");
        Console.WriteLine("PASS 0.2.0 update adds Animated Items, Visual Effects+ and Polytone, VFX+ at highest priority");

        var footstepSettings = Path.Combine(dir, "config/presencefootsteps/userconfig.json5");
        Assert((int)JsonNode.Parse(File.ReadAllText(footstepSettings))!["volume"]!["clientPlayerVolume"]! == 25,
            "quiet footsteps after clean installation and updates");
        File.WriteAllText(footstepSettings, """{"volume":{"clientPlayerVolume":100,"otherPlayerVolume":61}}""");
        await Install();
        Assert(File.ReadAllText(footstepSettings) ==
            """{"volume":{"clientPlayerVolume":25,"otherPlayerVolume":61}}""", "cap only local player footsteps");
        Console.WriteLine("PASS footstep gain cap on reinstall preserves other sound settings");

        // Use different bytes so download/cache reuse cannot mask a failed update.
        var before = Snapshot(dir);
        string oldList = File.ReadAllText(profiles);
        (catalog, plan) = Fixture(1, unsafeEntry: true);
        var unsafeZip = await ExpectFailure(() => Install(), "archive traversal");
        Assert(unsafeZip.Message.Contains("Unsafe archive") && !Directory.EnumerateFiles(temp, "escaped.txt",
            SearchOption.AllDirectories).Any() && before.SequenceEqual(Snapshot(dir)), "unsafe archive containment");
        (catalog, plan) = Fixture(1);
        foreach (var fault in new[] { Fault.Corrupt, Fault.Truncate, Fault.Disconnect, Fault.Cancel })
        {
            server.FaultMode = fault;
            var count = server.Requests;
            await ExpectFailure(() => Install(true, cancellation.Token), fault.ToString());
            Assert(server.Requests > count && before.SequenceEqual(Snapshot(dir))
                && oldList == File.ReadAllText(profiles), $"old instance after {fault}");
        }
        server.FaultMode = Fault.None;
        records["mine"]!["name"] = "CozyCraft " + game;
        string collision = list.ToJsonString();
        File.WriteAllText(profiles, collision);
        var conflict = await ExpectFailure(() => Install(), "launcher name collision");
        Assert(conflict is InvalidOperationException && conflict.Message.Contains("Another launcher installation")
            && before.SequenceEqual(Snapshot(dir)) && File.ReadAllText(profiles) == collision, "rollback after launcher failure");
        Assert(!Directory.EnumerateDirectories(Path.Combine(root, "CozyCraft"), "stage-*").Any(), "temporary folder cleanup");
        Assert(globals.All(g => File.ReadAllText(Path.Combine(root, g)) == g), "global game files");
        Console.WriteLine("PASS interrupted update and launcher rollback preserve the old profile and global files");
    }
}
