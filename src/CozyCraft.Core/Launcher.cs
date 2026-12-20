using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

/// <summary>Registers a client using Fabric Meta and the local Java Edition launcher profile list.</summary>
public static class Launcher
{
    public static string DefaultRoot { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");

    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };
    private const int MaxProfileBytes = 32 * 1024 * 1024;
    private const int MaxFabricBytes = 512 * 1024;

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int GetPackagesByPackageFamily(string family, ref uint count, nint names,
        ref uint length, nint buffer);

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    private static string Identify(string root)
    {
        // A non-default root is used by the isolated integration tests.
        if (!SamePath(root, DefaultRoot)) return "Isolated launcher profile";
        uint count = 0, length = 0;
        if (OperatingSystem.IsWindows() &&
            GetPackagesByPackageFamily("Microsoft.4297127D64EC6_8wekyb3d8bbwe", ref count, 0,
                ref length, 0) is 122 or 0 && count > 0)
            return "Minecraft Launcher (Microsoft Store)";

        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            if (File.Exists(Path.Combine(Environment.GetFolderPath(folder), "Minecraft Launcher", "MinecraftLauncher.exe")))
                return "Minecraft Launcher (desktop)";
        throw new InvalidOperationException("Install the official Minecraft Launcher in its default location.");
    }

    private static void CheckClosed(string root)
    {
        if (!SamePath(root, DefaultRoot)) return;
        foreach (var name in new[] { "MinecraftLauncher", "Minecraft", "javaw", "java" })
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                foreach (var process in processes)
                {
                    if (process.HasExited) continue;
                    // Never inspect command lines, which can include login credentials.
                    if (name is "MinecraftLauncher" or "Minecraft" ||
                        process.MainWindowTitle.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase) ||
                        process.MainModule?.FileName.Contains(@"\runtime\java-runtime-", StringComparison.OrdinalIgnoreCase) == true)
                        throw new InvalidOperationException("Close Minecraft and Minecraft Launcher before installing.");
                }
            }
            finally { foreach (var process in processes) process.Dispose(); }
        }
    }

    private static void RejectLink(string path)
    {
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("CozyCraft cannot register through a symbolic link or junction.");
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    private static string ProfileList(string root)
    {
        RejectLink(root);
        string[] names = ["launcher_profiles.json", "launcher_profiles_microsoft_store.json"];
        var matches = names.Select(name => Path.Combine(root, name)).Where(File.Exists).ToArray();
        if (matches.Length == 0)
            throw new InvalidOperationException("Open Minecraft Launcher, start Java Edition once, then close both.");
        if (matches.Length > 1)
            throw new InvalidOperationException("Two launcher profile lists found. The active list is ambiguous.");
        RejectLink(matches[0]);
        if (new FileInfo(matches[0]).Length is 0 or > MaxProfileBytes)
            throw new InvalidDataException("Invalid launcher profile list size.");
        return matches[0];
    }

    private static int BomLength(byte[] bytes) => bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? 3 : 0;

    private static JsonObject ReadProfiles(byte[] bytes)
    {
        if (JsonNode.Parse(bytes.AsSpan(BomLength(bytes)), documentOptions: Strict) is not JsonObject root ||
            root["profiles"] is not JsonObject profiles)
            throw new InvalidDataException("Unsupported Minecraft Launcher profile list.");
        if (root.ContainsKey("authenticationDatabase") || root.ContainsKey("clientToken"))
            throw new InvalidOperationException("This legacy profile list includes account data. Update Minecraft Launcher first.");
        return profiles;
    }

    public static string Describe(string root)
    {
        try
        {
            var title = Identify(root);
            ReadProfiles(File.ReadAllBytes(ProfileList(root)));
            return title;
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException
            or InvalidDataException or JsonException)
        {
            return e is InvalidOperationException ? e.Message : "Minecraft Launcher profile list is unreadable.";
        }
    }

    public static void Validate(string root)
    {
        Identify(root);
        CheckClosed(root);
        ReadProfiles(File.ReadAllBytes(ProfileList(root)));
    }

    public static void ValidateFabric(byte[] fabricProfile, string minecraftVersion, string loaderVersion) =>
        ParseFabric(fabricProfile, minecraftVersion, loaderVersion);

    private static JsonObject ParseFabric(byte[] data, string mc, string loader)
    {
        const string release = @"\A[0-9]{1,4}(?:\.[0-9]{1,4}){1,3}\z";
        if (!Regex.IsMatch(mc, release) || !Regex.IsMatch(loader, release) ||
            data.Length is 0 or > MaxFabricBytes ||
            JsonNode.Parse(data, documentOptions: Strict) is not JsonObject json ||
            json.Any(p => p.Key is not ("id" or "type" or "time" or "releaseTime" or "inheritsFrom" or
                "mainClass" or "arguments" or "libraries")) ||
            (string?)json["id"] != $"fabric-loader-{loader}-{mc}" ||
            (string?)json["type"] != "release" || (string?)json["inheritsFrom"] != mc ||
            (string?)json["mainClass"] != "net.fabricmc.loader.impl.launch.knot.KnotClient" ||
            json["libraries"] is not JsonArray libraries || json["arguments"] is not JsonObject args ||
            args.Count != 2 || args["game"] is not JsonArray { Count: 0 } ||
            args["jvm"] is not JsonArray jvm || jvm.Any(arg => (string?)arg is not
                ("-XX:+UnlockDiagnosticVMOptions" or "-XX:-UseBASE64Intrinsics" or "-DFabricMcEmu= net.minecraft.client.main.Main ")))
            throw new InvalidDataException("Unsupported Fabric Meta client profile or version mismatch.");

        const string dependency =
            @"\A(?:net\.fabricmc:sponge-mixin|org\.ow2\.asm:asm(?:-analysis|-commons|-tree|-util)?):[0-9][0-9A-Za-z.+-]*\z";
        var names = new HashSet<string>();
        var expected = $"net.fabricmc:fabric-loader:{loader}";
        foreach (var node in libraries)
        {
            if (node is not JsonObject lib ||
                lib.Any(p => p.Key is not ("name" or "url" or "size" or "md5" or "sha1" or "sha256" or "sha512")) ||
                (string?)lib["url"] != "https://maven.fabricmc.net/" ||
                (string?)lib["name"] is not string name || !names.Add(name) ||
                (name != expected && name != $"net.fabricmc:intermediary:{mc}" && !Regex.IsMatch(name, dependency)))
                throw new InvalidDataException("Unexpected Fabric library, version or download origin.");
        }
        if (!names.Contains(expected)) throw new InvalidDataException("Missing Fabric Loader library.");
        return json;
    }

    // Replace just our JSON value, keeping all other profiles and settings byte-for-byte intact.
    private static byte[] UpdateList(byte[] bytes, string mc, string gameDir, string versionId)
    {
        var profiles = ReadProfiles(bytes);
        string key = $"cozycraft-{mc}", name = $"CozyCraft {mc}";
        foreach (var (id, value) in profiles)
        {
            if (value is not JsonObject entry) throw new InvalidDataException("Invalid launcher installation record.");
            var dir = (string?)entry["gameDir"];
            bool sameDir = !string.IsNullOrEmpty(dir) && Path.IsPathFullyQualified(dir) && SamePath(dir, gameDir);
            if (id == key ? !sameDir : sameDir || (string?)entry["name"] == name)
                throw new InvalidOperationException($"Another launcher installation already uses the {name} name, ID or directory.");
        }

        var now = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        var profile = profiles[key]?.AsObject() ?? new JsonObject { ["created"] = now, ["lastUsed"] = now };
        profile["type"] = "custom";
        profile["name"] = name;
        profile["icon"] = "Furnace_On";
        profile["lastVersionId"] = versionId;
        profile["gameDir"] = gameDir;
        string body = profile.ToJsonString();

        int offset = BomLength(bytes);
        var reader = new Utf8JsonReader(bytes.AsSpan(offset));
        while (reader.Read())
        {
            if (reader.CurrentDepth != 1 || reader.TokenType != JsonTokenType.PropertyName ||
                !reader.ValueTextEquals("profiles"u8)) continue;
            reader.Read();
            if (!profiles.ContainsKey(key))
            {
                int insert = offset + (int)reader.BytesConsumed;
                var pair = $"\"{key}\":{body}" + (profiles.Count == 0 ? "" : ",");
                return [.. bytes.AsSpan(0, insert), .. Encoding.UTF8.GetBytes(pair), .. bytes.AsSpan(insert)];
            }
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                bool found = reader.ValueTextEquals(key);
                reader.Read();
                int start = offset + (int)reader.TokenStartIndex;
                reader.Skip();
                if (found)
                    return [.. bytes.AsSpan(0, start), .. Encoding.UTF8.GetBytes(body), .. bytes.AsSpan(offset + (int)reader.BytesConsumed)];
            }
            break;
        }
        throw new InvalidDataException("Could not locate the launcher installation record.");
    }

    private static void Publish(string path, byte[] bytes, Action<string> commit)
    {
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(bytes))
                throw new IOException("Failed to verify staged launcher metadata.");
            commit(temp);
        }
        catch
        {
            File.Delete(temp);
            throw;
        }
    }

    private static void VerifyExisting(string file, JsonObject expected)
    {
        if (new FileInfo(file).Length is 0 or > MaxFabricBytes ||
            JsonNode.Parse(File.ReadAllBytes(file), documentOptions: Strict) is not JsonObject actual)
            throw new InvalidDataException("Invalid existing CozyCraft version.");

        // Fabric Meta regenerates these timestamps, even for the same release.
        foreach (var key in new[] { "time", "releaseTime" })
        {
            actual.Remove(key);
            expected.Remove(key);
        }
        if (!JsonNode.DeepEquals(actual, expected))
            throw new InvalidDataException("The existing CozyCraft Fabric definition differs from Fabric Meta. It was left intact.");
    }

    /// <summary>Call once, at commit, after swapping the fully validated instance into gameDir.</summary>
    public static void Register(string root, string gameDir, string minecraftVersion, string loaderVersion, byte[] fabricProfile)
    {
        var version = ParseFabric(fabricProfile, minecraftVersion, loaderVersion);
        string versionId = $"cozycraft-fabric-loader-{loaderVersion}-{minecraftVersion}";
        version["id"] = versionId;
        var managed = Path.Combine(root, "CozyCraft");
        var instances = Path.Combine(managed, "instances");
        gameDir = Path.GetFullPath(gameDir);
        if (!SamePath(gameDir, Path.Combine(instances, minecraftVersion)) || !Directory.Exists(gameDir))
            throw new InvalidOperationException("The CozyCraft game directory is missing or outside its assigned location.");

        Identify(root);
        CheckClosed(root);
        var list = ProfileList(root);
        var versions = Path.Combine(root, "versions");
        var directory = Path.Combine(versions, versionId);
        var file = Path.Combine(directory, versionId + ".json");
        foreach (var path in new[] { managed, instances, gameDir, versions, directory, file }) RejectLink(path);
        var before = File.ReadAllBytes(list);
        var after = UpdateList(before, minecraftVersion, gameDir, versionId);
        ReadProfiles(after);
        bool newVersion = !Directory.Exists(directory);
        if (!newVersion) VerifyExisting(file, version);

        bool published = false;
        try
        {
            if (newVersion)
            {
                Directory.CreateDirectory(directory);
                Publish(file, Encoding.UTF8.GetBytes(version.ToJsonString()), tmp => File.Move(tmp, file));
                published = true;
            }
            if (!before.AsSpan().SequenceEqual(after))
            {
                Publish(list, after, temp =>
                {
                    CheckClosed(root);
                    // Exclude in-place writers until the atomic rename completes.
                    using var guard = new FileStream(list, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    if (ProfileList(root) != list || !File.ReadAllBytes(list).AsSpan().SequenceEqual(before))
                        throw new IOException("Launcher profiles changed during setup. Close the launcher and try again.");
                    File.Replace(temp, list, null);
                });
            }
        }
        catch
        {
            if (published) File.Delete(file);
            if (newVersion && Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
            throw;
        }
    }
}
