using System.IO.Compression;
using System.Text.Json;
using CozyCraft.Core;

internal static class FabricRequirementTests
{
    public static void Run()
    {
        var stage = Directory.CreateTempSubdirectory("CozyCraft-FabricRules-");
        try { Verify(stage.FullName); }
        finally { stage.Delete(true); }
    }

    static void Verify(string root)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, "mods")).FullName;
        var components = new Dictionary<string, (string Id, string Version)>
        {
            ["1757481"] = ("weatherglass", "0.6.2+26.3-fabric"),
            ["1869941"] = ("hmi_iris_fix", "1.0.0"),
            ["1743441"] = ("cinematic", "0.18.2"),
            ["AANobbMI"] = ("sodium", "0.9.3+mc26.3"),
            ["3qAYkBMB"] = ("polytone", "26.3-6.9.1"),
            ["YL57xq9U"] = ("iris", "1.12.3+mc26.3"),
            ["P7dR8mSH"] = ("fabric-api", "0.170.0+26.3"),
            ["AP8rDDLS"] = ("hmi_animations", "6.0.1-fabric-26.3")
        };
        // The labels disagree with the JARs on purpose. Depend on actual mod metadata.
        var files = components.Keys.Select(k => new Artifact(k, "fixture", "9.99", "release",
            k + ".jar", "", 0, null, [])).ToArray();
        var pack = new PackageLock("fixture", "26.3", "0.20.1", "", files);
        void Write(string project, string rules = "", string? name = null, string? version = null,
            string environment = "client", bool duplicate = false)
        {
            var mod = components[project];
            var head = JsonSerializer.Serialize(new { schemaVersion = 1, id = name ?? mod.Id,
                version = version ?? mod.Version, environment });
            using var file = File.Create(Path.Combine(dir, project + ".jar"));
            using var zip = new ZipArchive(file, ZipArchiveMode.Create);
            for (int i = 0; i < (duplicate ? 2 : 1); i++)
            {
                using var writer = new StreamWriter(zip.CreateEntry("fabric.mod.json").Open());
                writer.Write(rules == "" ? head : head[..^1] + "," + rules + "}");
            }
        }
        void Reject(string reason, PackageLock? locked = null, int java = 25)
        {
            try { FabricRequirements.Verify(root, locked ?? pack, java); }
            catch (InvalidDataException ex) when (ex.Message.Contains(reason, StringComparison.Ordinal)) { return; }
            throw new Exception($"Missing Fabric rejection for {reason}.");
        }
        const string weather = "\"depends\":{\"minecraft\":\"~26.3\",\"fabric-api\":\"*\"}";
        const string crash = "\"depends\":{\"minecraft\":\"26.3.x\",\"iris\":\"1.12.*\",\"fabricloader\":\">=0.20.0\"}";
        const string cinematic = "\"depends\":{\"minecraft\":\"26.3\",\"java\":\">=25\",\"fabric-api\":\">=0.163.0+26.3\"}";
        const string polytone = """ "depends":{"minecraft":">=26.3 <26.3.1","fabric-api":">=0.162.0+26.3","fabricloader":">=0.19.3"},"breaks":{"sodium":"<0.9","nautilus_studio":"<26.3-1.14.1"} """;
        Write("AANobbMI", """ "breaks":{"polytone":"<=26.3-6.8.6"} """);
        Write("3qAYkBMB", polytone);
        Write("1757481", weather);
        Write("1869941", crash);
        Write("1743441", cinematic);
        Write("P7dR8mSH");
        Write("YL57xq9U");
        Write("AP8rDDLS");
        FabricRequirements.Verify(root, pack, 25);
        Write("3qAYkBMB", polytone, version: "26.3-6.8.6");
        Reject("Polytone");
        Write("3qAYkBMB", polytone);
        Write("AANobbMI", version: "0.8.9");
        Reject("sodium");
        Write("AANobbMI");
        Console.WriteLine("PASS Polytone, Fabric API and Sodium compatibility in both directions");
        Reject("minecraft", pack with { Minecraft = "26.4" });
        Reject("fabricloader", pack with { Fabric = "0.19.9" });
        Reject("java", java: 24);
        Write("YL57xq9U", version: "1.13.0");
        Reject("iris");
        Write("YL57xq9U");
        Write("P7dR8mSH", version: "0.163.0-beta.1+26.3");
        Reject("fabric-api");
        Write("P7dR8mSH", version: "0.163.0+other");
        FabricRequirements.Verify(root, pack, 25);
        Write("1757481", "\"depends\":{\"minecraft\":[\"=26.2\",\">=26.3 <26.4\"],\"hmi_animations\":\"^6.0.0\",\"iris\":\"1.X\"},\"breaks\":{\"iris\":\">1.12.3\"}");
        FabricRequirements.Verify(root, pack, 25);
        Write("1757481", weather + ",\"breaks\":{\"iris\":[\"1.11.0\",\"1.12.x\"]}");
        Reject("iris");
        Write("1757481", "\"depends\":{\"minecraft\":\"26.3\",\"unreviewed-library\":\"*\"}");
        Reject("unreviewed-library");
        Write("1757481", "\"depends\":{\"minecraft\":[\"26.3\",\"26.3 || 26.4\"]}");
        Reject("minecraft");
        Write("1757481", weather, environment: "server");
        Reject("weatherglass");
        Write("1757481", weather, duplicate: true);
        Reject("weatherglass");
        Write("1757481", weather, name: "wrongproject");
        Reject("weatherglass");
        Write("1757481", "\"depends\":{\"minecraft\":\"~26.4\"}");
        Write("1869941", crash.Replace("26.3.x", "26.4.x"));
        Write("1743441", cinematic.Replace("26.3", "26.4"));
        Write("3qAYkBMB", polytone.Replace("26.3", "26.4"), version: "26.4-7.0.0");
        FabricRequirements.Verify(root, pack with { Minecraft = "26.4" }, 25);
        Console.WriteLine("PASS Fabric metadata, version ranges, dependencies, breaks and a synthetic 26.4 upgrade");
    }
}
