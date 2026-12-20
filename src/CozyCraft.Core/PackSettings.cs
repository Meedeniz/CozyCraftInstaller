using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

/// <summary>Applies the preset to an isolated, verified staging tree. Never pass the global game directory.</summary>
public static class PackSettings
{
    public static string[] ManagedFiles(string shaderFileName)
    {
        CheckZipName(shaderFileName);
        return ["options.txt", "config/holdmyitems.json", "config/iris.properties", $"shaderpacks/{shaderFileName}.txt",
            .. Footsteps.Files];
    }

    public static void Apply(string gameDir, string minecraftVersion, string shaderFileName,
        string freshFileName, string stuffFileName, string animatedFileName, string vfxFileName, int dataVersion,
        IEnumerable<string> priorPacks)
    {
        var files = ManagedFiles(shaderFileName).Select(name => Path.Combine(gameDir, name)).ToArray();
        CheckZipName(freshFileName);
        CheckZipName(stuffFileName);
        CheckZipName(animatedFileName);
        CheckZipName(vfxFileName);
        var retired = priorPacks.Select(name => "file/" + name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // Mojang's version.json inside each verified client JAR provides world_version.
        if (!Catalog.Supported(minecraftVersion) || dataVersion < 5023)
            throw new InvalidDataException("This Minecraft settings format has not been verified.");
        foreach (var path in files.Append(gameDir).Concat(new[] { "config", "mods", "resourcepacks", "shaderpacks" }
                     .Select(dir => Path.Combine(gameDir, dir))))
            RejectLink(path);
        VerifyLayout(gameDir, shaderFileName, freshFileName, stuffFileName, animatedFileName, vfxFileName);

        var options = ReadLines(files[0], Encoding.UTF8);
        string[] packs = [
            "vanilla", "continuity:default", "continuity:glass_pane_culling_fix",
            $"file/{animatedFileName}", $"file/{stuffFileName}", $"file/{freshFileName}",
            "subtle_effects:biome_color_water_particles", "holdmyitems:pack_test", $"file/{vfxFileName}"
        ];
        // Put user additions below the managed packs. Retire filenames from older releases.
        string[] ExtraPacks(string key)
        {
            var line = options.LastOrDefault(s => s.StartsWith(key + ":", StringComparison.Ordinal));
            if (line is null) return [];
            var entries = JsonSerializer.Deserialize<string[]>(line[(key.Length + 1)..])
                          ?? throw new InvalidDataException($"Invalid {key} in CozyCraft options.txt.");
            return entries.Where(x => !string.IsNullOrEmpty(x) && !packs.Contains(x)
                    && !retired.Contains(x))
                .Distinct().ToArray();
        }
        string[] active = ["vanilla", .. ExtraPacks("resourcePacks"), .. packs.Skip(1)];
        var incompatible = ExtraPacks("incompatibleResourcePacks");
        // 26.3 uses borderless fullscreen when exclusive mode is off. Skip only
        // the welcome screen, preserving any existing narrator and hotkey choices.
        Dictionary<string, string> preset = new(StringComparer.Ordinal)
        {
            ["version"] = dataVersion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["fullscreen"] = "true",
            ["exclusiveFullscreen"] = "false",
            ["onboardAccessibility"] = "false",
            ["resourcePacks"] = JsonSerializer.Serialize(active),
            ["incompatibleResourcePacks"] = JsonSerializer.Serialize(incompatible)
        };
        options.RemoveAll(line => preset.ContainsKey(line.Split(':', 2)[0]));
        foreach (var (key, value) in preset) options.Add($"{key}:{value}");

        var hmi = File.Exists(files[1])
            ? JsonNode.Parse(File.ReadAllText(files[1])) as JsonObject
                ?? throw new InvalidDataException("Invalid CozyCraft Hold My Items settings.")
            : new JsonObject();
        hmi["blocksAs3D"] = true;
        var iris = UpdateProperties(files[2], ("enableShaders", "true"), ("shaderPack", shaderFileName));
        var lighting = UpdateProperties(files[3], ("HELD_LIGHTING_MODE", "2"));

        Directory.CreateDirectory(Path.Combine(gameDir, "config"));
        File.WriteAllLines(files[0], options);
        File.WriteAllText(files[1], hmi.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllLines(files[2], iris, Encoding.Latin1);
        File.WriteAllLines(files[3], lighting, Encoding.Latin1);
        Footsteps.Apply(gameDir);
    }

    private static List<string> ReadLines(string path, Encoding encoding) =>
        File.Exists(path) ? File.ReadAllLines(path, encoding).ToList() : [];

    private static List<string> UpdateProperties(string path, params (string Key, string Value)[] changes)
    {
        var lines = ReadLines(path, Encoding.Latin1);
        foreach (var (key, value) in changes)
        {
            lines.RemoveAll(line => line.TrimStart().Split([' ', '\t', '\f', '=', ':'], 2)[0] == key);
            // Java Properties.load(InputStream) expects Latin-1 and Unicode escapes.
            var escaped = Regex.Replace(value, @"[^\x20-\x7e]", m => $@"\u{(int)m.Value[0]:X4}");
            lines.Add($"{key}={escaped}");
        }
        return lines;
    }

    private static void CheckZipName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim() != name || name != Path.GetFileName(name)
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(['/', '\\', ':']) >= 0
            || !name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected a single, safe pack ZIP filename.");
    }

    private static void RejectLink(string path)
    {
        if (new FileInfo(path).LinkTarget is not null || new DirectoryInfo(path).LinkTarget is not null)
            throw new InvalidDataException("A linked file or directory was found in the staging tree.");
    }

    private static void VerifyLayout(string dir, string shader, string fresh, string stuff, string animated, string vfx)
    {
        foreach (var file in new[] { fresh, stuff, animated, vfx })
        {
            var path = Path.Combine(dir, "resourcepacks", file);
            RejectLink(path);
            using var zip = ZipFile.OpenRead(path);
            Require(zip, "pack.mcmeta", file);
            if (file == animated)
            {
                Require(zip, "assets/minecraft/textures/item/diamond.png", file);
                using var animation = JsonDocument.Parse(ReadEntry(zip,
                    "assets/minecraft/textures/item/diamond.png.mcmeta", file));
                if (!animation.RootElement.TryGetProperty("animation", out var frames) || frames.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Animated Items is missing its animation metadata.");
            }
            if (file == vfx && !zip.Entries.Any(e => e.FullName.Contains("/polytone/") && e.FullName.EndsWith(".json")))
                throw new InvalidDataException("Visual Effects+ is missing its Polytone definitions.");
        }
        var shaderPath = Path.Combine(dir, "shaderpacks", shader);
        RejectLink(shaderPath);
        using (var zip = ZipFile.OpenRead(shaderPath))
        {
            if (!ReadEntry(zip, "shaders/lang/en_US.lang", shader).Split('\n')
                    .Any(s => s.Trim() == "value.HELD_LIGHTING_MODE.2=Normal")
                || !ReadEntry(zip, "shaders/shaders.properties", shader).Contains("HELD_LIGHTING_MODE"))
                throw new InvalidDataException($"{shader} does not expose the verified Normal handheld lighting option.");
        }

        Dictionary<string, string[]> required = new()
        {
            ["continuity"] = ["resourcepacks/default/pack.mcmeta", "resourcepacks/glass_pane_culling_fix/pack.mcmeta"],
            ["subtle_effects"] = ["resourcepacks/biome_color_water_particles/pack.mcmeta"],
            ["hmi_animations"] = ["resourcepacks/pack_test/pack.mcmeta", "com/holdmylua/source/config/HmiConfig.class"],
            ["iris"] = ["net/irisshaders/iris/config/IrisConfig.class"]
        };
        foreach (var jar in Directory.EnumerateFiles(Path.Combine(dir, "mods"), "*.jar"))
        {
            RejectLink(jar);
            using var zip = ZipFile.OpenRead(jar);
            // Some unrelated Fabric mods have literal newlines in their descriptions.
            // Only inspect metadata for archives that can supply this preset.
            if (zip.GetEntry("fabric.mod.json") is null ||
                !required.Values.Any(entries => zip.GetEntry(entries[0]) != null)) continue;
            using var metadata = JsonDocument.Parse(ReadEntry(zip, "fabric.mod.json", Path.GetFileName(jar)));
            if (!metadata.RootElement.TryGetProperty("id", out var prop) || prop.GetString() is not { } id
                || !required.Remove(id, out var entries)) continue;
            foreach (var entry in entries) Require(zip, entry, id);
            if (required.Count == 0) return;
        }
        throw new InvalidDataException($"Missing mods for the preset: {string.Join(", ", required.Keys)}.");
    }

    private static ZipArchiveEntry Require(ZipArchive zip, string name, string owner) =>
        zip.GetEntry(name) ?? throw new InvalidDataException($"{owner} lacks {name}. The preset needs review.");

    private static string ReadEntry(ZipArchive zip, string name, string owner)
    {
        var entry = Require(zip, name, owner);
        if (entry.Length > 1024 * 1024) throw new InvalidDataException($"Unexpectedly large {name} in {owner}.");
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }
}
