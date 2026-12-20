using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

// Mojang's client version.json supplies the data version used in options.txt.
// The installer never runs, persists, extracts or redistributes the client.
internal static class MinecraftSettingsVersion
{
    const string Manifest = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
    const int MaxJson = 4 * 1024 * 1024, MaxClient = 128 * 1024 * 1024;
    static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false, MaxDepth = 32 };

    // Verified against the Mojang release clients and their Options constants.
    static (int DataVersion, int JavaMajor)? Reviewed(string mc) => mc switch
    {
        "26.3" => (5023, 25),
        "26.4" => (5136, 25),
        "26.4.1" => (5141, 25),
        _ => null
    };

    internal static bool Known(string mc) => Reviewed(mc).HasValue;

    internal static async Task<(int DataVersion, int JavaMajor)> Get(string mc, HttpClient http, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (Reviewed(mc) is { } known) return known;
        if (!Catalog.Supported(mc))
            throw new InvalidDataException("Expected a supported Minecraft release.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var ct = timeout.Token;
        try
        {
            using var index = Json(await Fetch(http, Manifest, null, null, ct));
            var matches = index.RootElement.GetProperty("versions").EnumerateArray()
                .Where(e => Text(e, "id") == mc && Text(e, "type") == "release").Take(2).ToArray();
            if (matches.Length != 1) throw new InvalidDataException($"No unique Mojang release for Minecraft {mc}.");
            var release = matches[0];
            string versionHash = Digest(release);
            string metadata = $"https://piston-meta.mojang.com/v1/packages/{versionHash}/{mc}.json";
            if (Text(release, "url") != metadata) throw new InvalidDataException("Unexpected Mojang release URL.");

            using var version = Json(await Fetch(http, metadata, versionHash, null, ct));
            var info = version.RootElement;
            if (Text(info, "id") != mc || Text(info, "type") != "release")
                throw new InvalidDataException("Minecraft release metadata does not match the requested release.");
            var java = info.GetProperty("javaVersion");
            int major = java.GetProperty("majorVersion").GetInt32();
            var client = info.GetProperty("downloads").GetProperty("client");
            int size = client.GetProperty("size").GetInt32();
            string sha = Digest(client);
            string url = $"https://piston-data.mojang.com/v1/objects/{sha}/client.jar";
            if (major is < 25 or > ushort.MaxValue - 44 || size is <= 0 or > MaxClient || Text(client, "url") != url)
                throw new InvalidDataException("Unexpected Minecraft client metadata.");

            using var bytes = await Fetch(http, url, sha, size, ct);
            using var archive = new ZipArchive(bytes, ZipArchiveMode.Read);
            if (archive.Entries.Count > 100_000) throw new InvalidDataException("Too many client entries.");
            using var inner = JsonDocument.Parse(Entry(archive, "version.json", 64 * 1024), Strict);
            var game = inner.RootElement;
            int data = game.GetProperty("world_version").GetInt32();
            if (Text(game, "id") != mc || Text(game, "series_id") != "main" || !game.GetProperty("stable").GetBoolean() ||
                game.GetProperty("java_version").GetInt32() != major || Text(game, "java_component") != Text(java, "component")
                || data <= 0)
                throw new InvalidDataException("Minecraft client version does not match Mojang's release metadata.");

            CheckOptions(Entry(archive, "net/minecraft/client/Options.class", 2 * 1024 * 1024), major);
            ct.ThrowIfCancellationRequested();
            return (data, major);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException
            or FormatException or OverflowException or EndOfStreamException)
        {
            throw new InvalidDataException($"Could not verify the Minecraft {mc} options format.", ex);
        }
    }

    static JsonDocument Json(MemoryStream data)
    {
        using (data) return JsonDocument.Parse(data, Strict);
    }

    static string Text(JsonElement item, string key) =>
        item.GetProperty(key).GetString() ?? throw new InvalidDataException($"Missing Mojang field {key}.");

    static string Digest(JsonElement item)
    {
        string sha = Text(item, "sha1");
        if (!Regex.IsMatch(sha, @"\A[a-f0-9]{40}\z")) throw new InvalidDataException("Invalid Mojang digest.");
        return sha;
    }

    // The production handler disables automatic redirects. Only internally constructed
    // URLs are requested. ResponseHeadersRead bypasses the shared client's buffer limit.
    static async Task<MemoryStream> Fetch(HttpClient http, string url, string? sha, int? size, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode != HttpStatusCode.OK ||
            response.RequestMessage?.RequestUri is { } final && final.AbsoluteUri != url)
            throw new InvalidDataException($"Unexpected response from Mojang ({(int)response.StatusCode}).");
        long? advertised = response.Content.Headers.ContentLength;
        int limit = size ?? MaxJson;
        if (advertised > limit || size.HasValue && advertised.HasValue && size != advertised)
            throw new InvalidDataException("Unexpected Mojang download length.");
        await using var input = await response.Content.ReadAsStreamAsync(ct);
        var bytes = new MemoryStream(size ?? 4096);
        byte[] buffer = new byte[81920];
        int n;
        while ((n = await input.ReadAsync(buffer, ct)) != 0)
        {
            if (bytes.Length + n > limit) throw new InvalidDataException("Mojang download too large.");
            bytes.Write(buffer, 0, n);
        }
        if (bytes.Length == 0 || size.HasValue && bytes.Length != size ||
            advertised.HasValue && bytes.Length != advertised)
            throw new InvalidDataException("Incomplete Mojang download.");
        // SHA-1 is the checksum format supplied by Mojang for both files.
        if (sha != null && !SHA1.HashData(bytes.GetBuffer().AsSpan(0, (int)bytes.Length)).AsSpan()
                .SequenceEqual(Convert.FromHexString(sha)))
            throw new InvalidDataException("Mojang download checksum mismatch.");
        bytes.Position = 0;
        return bytes;
    }

    static byte[] Entry(ZipArchive zip, string name, int maximum)
    {
        var entries = zip.Entries.Where(e => e.FullName == name).Take(2).ToArray();
        if (entries.Length != 1 || entries[0].Length <= 0 || entries[0].Length > maximum)
            throw new InvalidDataException($"Missing, duplicate or oversized client entry: {name}.");
        using var stream = entries[0].Open();
        byte[] data = new byte[(int)entries[0].Length];
        stream.ReadExactly(data);
        if (stream.ReadByte() != -1) throw new InvalidDataException($"Invalid client entry length: {name}.");
        return data;
    }

    // Match exact Java string literals. Matching field names or arbitrary byte
    // substrings could mistake a renamed on-disk setting for an existing one.
    static void CheckOptions(byte[] bytes, int major)
    {
        using var input = new MemoryStream(bytes, false);
        using var reader = new BinaryReader(input);
        int U2() => BinaryPrimitives.ReverseEndianness(reader.ReadUInt16());
        if (BinaryPrimitives.ReverseEndianness(reader.ReadUInt32()) != 0xcafebabeU || U2() != 0 || U2() != major + 44)
            throw new InvalidDataException("Unknown Minecraft options class format.");
        int count = U2();
        var strings = new Dictionary<int, string>();
        var literals = new HashSet<int>();
        for (int i = 1; i < count; ++i)
        {
            int length;
            switch (reader.ReadByte())
            {
                case 1:
                    length = U2();
                    if (length <= 32) strings[i] = Encoding.ASCII.GetString(reader.ReadBytes(length));
                    else input.Position += length;
                    break;
                case 8: literals.Add(U2()); break;
                case 7 or 16 or 19 or 20: input.Position += 2; break;
                case 15: input.Position += 3; break;
                case 3 or 4 or 9 or 10 or 11 or 12 or 17 or 18: input.Position += 4; break;
                case 5 or 6: ++i; input.Position += 8; break;
                default: throw new InvalidDataException("Unknown Minecraft options constant type.");
            }
        }
        var keys = literals.Select(i => strings.GetValueOrDefault(i)).ToHashSet(StringComparer.Ordinal);
        if (input.Length - input.Position < 14 || !keys.IsSupersetOf(["options.txt", "version", "fullscreen",
            "exclusiveFullscreen", "onboardAccessibility", "resourcePacks", "incompatibleResourcePacks"]))
            throw new InvalidDataException("Minecraft's options format has changed. The profile was not updated.");
    }
}
