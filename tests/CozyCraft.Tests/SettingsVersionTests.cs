using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CozyCraft.Core;

internal static class SettingsVersionTests
{
    const string Future = "99.1", Component = "java-runtime-test";
    const int Java = 26;
    enum Fault
    {
        None, Snapshot, DuplicateRelease, OffsiteMetadata, BadMetadataHash, WrongId, OffsiteClient,
        BadClientHash, Truncated, DuplicateEntry, Unstable, WrongJava, WrongClassVersion, MissingLiteral, TruncatedClass
    }

    public static async Task Run()
    {
        var server = new Mojang(Fault.None);
        using var http = new HttpClient(server);
        foreach (var (mc, data) in new[] { ("26.3", 5023), ("26.4", 5136), ("26.4.1", 5141) })
            if (!MinecraftSettingsVersion.Known(mc) || await MinecraftSettingsVersion.Get(mc, http, default) != (data, 25))
                throw new Exception($"Incorrect reviewed options version for {mc}.");
        foreach (string mc in new[] { "26.2", "26.5-pre1", "../99.1", Future + "\n" })
        {
            try { await MinecraftSettingsVersion.Get(mc, http, default); }
            catch (InvalidDataException) { continue; }
            throw new Exception($"Accepted unsupported release {mc}.");
        }
        try
        {
            await MinecraftSettingsVersion.Get(Future, http, new CancellationToken(true));
            throw new Exception("Ignored cancellation.");
        }
        catch (OperationCanceledException) { }
        if (server.Requests != 0) throw new Exception("Unexpected network access for known or invalid releases.");
        if (MinecraftSettingsVersion.Known(Future) ||
            await MinecraftSettingsVersion.Get(Future, http, default) != (9001, Java) || server.Requests != 3)
            throw new Exception("Could not verify an unreviewed Minecraft release.");

        foreach (var fault in Enum.GetValues<Fault>().Where(f => f != Fault.None))
        {
            using var broken = new HttpClient(new Mojang(fault));
            try { await MinecraftSettingsVersion.Get(Future, broken, default); }
            catch (InvalidDataException) { continue; }
            throw new Exception($"Accepted bad Mojang data ({fault}).");
        }
        Console.WriteLine("PASS reviewed Minecraft options versions, synthetic future release and invalid Mojang data");
    }

    sealed class Mojang : HttpMessageHandler
    {
        readonly Dictionary<string, byte[]> responses = new();
        public int Requests { get; private set; }

        public Mojang(Fault fault)
        {
            byte[] jar = Client(fault);
            string hash = Convert.ToHexStringLower(SHA1.HashData(jar));
            string clientUrl = $"https://piston-data.mojang.com/v1/objects/{hash}/client.jar";
            var client = new { sha1 = hash, size = jar.Length, url = fault == Fault.OffsiteClient ? "https://example.org/client.jar" : clientUrl };
            byte[] metadata = JsonSerializer.SerializeToUtf8Bytes(new
            {
                id = fault == Fault.WrongId ? "99.2" : Future, type = "release",
                javaVersion = new { majorVersion = Java, component = Component }, downloads = new { client }
            });
            string sha1 = Convert.ToHexStringLower(SHA1.HashData(metadata));
            string url = $"https://piston-meta.mojang.com/v1/packages/{sha1}/{Future}.json";
            var entry = new { id = Future, type = fault == Fault.Snapshot ? "snapshot" : "release", sha1,
                url = fault == Fault.OffsiteMetadata ? "https://example.org/release.json" : url };
            var versions = Enumerable.Repeat(entry, fault == Fault.DuplicateRelease ? 2 : 1);
            responses["https://piston-meta.mojang.com/mc/game/version_manifest_v2.json"] =
                JsonSerializer.SerializeToUtf8Bytes(new { versions });
            // Both corruptions preserve parseable content, so only the digests can detect them.
            responses[url] = fault == Fault.BadMetadataHash ? [.. metadata, (byte)' '] : metadata;
            if (fault == Fault.BadClientHash) jar[10] ^= 1; // local ZIP timestamp
            responses[clientUrl] = fault == Fault.Truncated ? jar[..^1] : jar;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request, Content = new ByteArrayContent(responses[request.RequestUri!.AbsoluteUri])
            });
        }
    }

    static byte[] Client(Fault fault)
    {
        using var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, true))
        {
            for (int i = 0; i < (fault == Fault.DuplicateEntry ? 2 : 1); ++i)
            {
                using var version = zip.CreateEntry("version.json").Open();
                JsonSerializer.Serialize(version, new
                {
                    id = Future, world_version = 9001, series_id = "main", stable = fault != Fault.Unstable,
                    java_version = fault == Fault.WrongJava ? 25 : Java, java_component = Component
                });
            }
            // Only the class header and constant pool are inspected. No executable bytecode.
            using var options = zip.CreateEntry("net/minecraft/client/Options.class").Open();
            options.Write([0xca, 0xfe, 0xba, 0xbe, 0, 0, 0, (byte)(fault == Fault.WrongClassVersion ? 69 : Java + 44)]);
            if (fault != Fault.TruncatedClass)
            {
                string[] keys = ["options.txt", "version", "fullscreen", "exclusiveFullscreen",
                    "onboardAccessibility", "resourcePacks", "incompatibleResourcePacks"];
                options.Write([0, (byte)(1 + 2 * keys.Length)]);
                for (int i = 0; i < keys.Length; i++)
                {
                    options.Write([1, 0, (byte)keys[i].Length]);
                    options.Write(Encoding.ASCII.GetBytes(keys[i]));
                    // A field name alone must not count as a string literal.
                    byte tag = fault == Fault.MissingLiteral && i == 2 ? (byte)7 : (byte)8;
                    options.Write([tag, 0, (byte)(1 + 2 * i)]);
                }
                options.Write(new byte[14]);
            }
        }
        return bytes.ToArray();
    }
}
