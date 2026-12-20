using System.Text;
using System.Text.Json;

namespace CozyCraft.Core;

internal static class Footsteps
{
    // Kirin reads the first available format and creates JSON5 by default.
    internal static string[] Files => ["config/presencefootsteps/userconfig.json5",
        "config/presencefootsteps/userconfig.json"];

    internal static void Apply(string stageDir)
    {
        var files = Files.Select(name => Path.Combine(stageDir, name)).ToArray();
        foreach (var file in files) Installer.CheckPath(file);
        var path = files.FirstOrDefault(File.Exists) ?? files[0];
        var bytes = File.Exists(path) ? File.ReadAllBytes(path) : "{}"u8.ToArray();
        try
        {
            var result = SetPlayerVolume(bytes);
            if (ReferenceEquals(result, bytes)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, result);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid Presence Footsteps settings in {Path.GetFileName(path)}.", ex);
        }
    }

    // Only change the player's gain. Preserve the comments and remaining bytes
    // of Kirin's JSON5 output. Unspecified fields keep their defaults on load.
    private static byte[] SetPlayerVolume(byte[] bytes)
    {
        int bom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? 3 : 0;
        var reader = new Utf8JsonReader(bytes.AsSpan(bom), new JsonReaderOptions
        {
            CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
        });
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new JsonException();
        int insert = bom + (int)reader.BytesConsumed;
        int start = -1, end = -1, gain = 100;
        bool volumeFound = false, hasSibling = false;
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;
            int depth = reader.CurrentDepth;
            string key = reader.GetString()!;
            if (!reader.Read()) throw new JsonException();
            if (depth == 1 && key.Equals("volume", StringComparison.OrdinalIgnoreCase))
            {
                if (volumeFound || reader.TokenType != JsonTokenType.StartObject) throw new JsonException();
                volumeFound = true;
                insert = bom + (int)reader.BytesConsumed;
                hasSibling = false;
                continue;
            }
            if (depth == (volumeFound ? 2 : 1)) hasSibling = true;
            if (depth == 2 && key.Equals("clientPlayerVolume", StringComparison.OrdinalIgnoreCase))
            {
                if (start >= 0 || reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out gain)
                    || gain is < 0 or > 100) throw new JsonException();
                start = bom + (int)reader.TokenStartIndex;
                end = bom + (int)reader.BytesConsumed;
            }
            reader.Skip(); // Ignore similarly named options inside other categories.
        }
        if (gain <= 25) return bytes; // No amplification or compounding on updates.
        if (start >= 0) return [.. bytes.AsSpan(0, start), .. "25"u8, .. bytes.AsSpan(end)];
        var entry = volumeFound ? "\"clientPlayerVolume\":25" : "\"volume\":{\"clientPlayerVolume\":25}";
        return [.. bytes.AsSpan(0, insert), .. Encoding.UTF8.GetBytes(entry + (hasSibling ? "," : "")), .. bytes.AsSpan(insert)];
    }
}
