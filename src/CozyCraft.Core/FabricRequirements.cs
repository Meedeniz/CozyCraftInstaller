using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

// Check the selected JARs in staging. Provider version labels are not necessarily
// Fabric versions (e.g. Iris 1.12.3+26.3-fabric reports 1.12.3+mc26.3).
internal static class FabricRequirements
{
    static readonly (string Project, string Id, bool CheckRules)[] Reviewed =
    [
        ("1757481", "weatherglass", true),
        ("1869941", "hmi_iris_fix", true),
        ("1743441", "cinematic", true),
        ("3qAYkBMB", "polytone", true),
        ("AANobbMI", "sodium", false),
        ("YL57xq9U", "iris", false),
        ("P7dR8mSH", "fabric-api", false),
        ("AP8rDDLS", "hmi_animations", false)
    ];

    internal static void Verify(string gameDir, PackageLock pack, int javaMajor)
    {
        if (javaMajor <= 0) throw new InvalidDataException("Unknown Java version for the selected Minecraft release.");
        var versions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["minecraft"] = pack.Minecraft, ["fabricloader"] = pack.Fabric,
            ["java"] = javaMajor.ToString(CultureInfo.InvariantCulture)
        };
        var rules = new Dictionary<string, JsonElement>();
        JsonElement? sodium = null;
        foreach (var (project, id, checkRules) in Reviewed)
        {
            var files = pack.Files.Where(f => f.ProjectId == project).ToArray();
            if (files.Length != 1) throw new InvalidDataException($"Expected one {id} file.");
            var metadata = ReadMetadata(gameDir, files[0].FileName, id);
            if (id == "sodium") sodium = metadata;
            versions[id] = RequiredString(metadata, "version", id);
            if (checkRules) rules.Add(id, metadata);
        }

        foreach (var (id, metadata) in rules)
        {
            if (!metadata.TryGetProperty("depends", out var requires) || requires.ValueKind != JsonValueKind.Object
                || !requires.TryGetProperty("minecraft", out _))
                throw new InvalidDataException($"{id} has no verified Minecraft requirement.");
            Check(id, requires, versions, false);
            if (metadata.TryGetProperty("breaks", out var breaks)) Check(id, breaks, versions, true);
        }
        // Sodium ships its own incompatibility range for older Polytone builds.
        if (sodium is { } renderer && renderer.TryGetProperty("breaks", out var conflicts)
            && conflicts.TryGetProperty("polytone", out var blocked) && Matches(versions["polytone"], blocked))
            throw new InvalidDataException($"Sodium rejects Polytone {versions["polytone"]} ({blocked}).");
    }

    static string RequiredString(JsonElement obj, string name, string id)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 and <= 256 } result)
            throw new InvalidDataException($"Invalid {name} in {id} metadata.");
        return result;
    }

    static JsonElement ReadMetadata(string dir, string name, string id)
    {
        if (Path.GetFileName(name) != name || name.IndexOfAny(['/', '\\', ':']) >= 0 ||
            !name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Invalid archive path for {id}.");
        var path = Path.Combine(dir, "mods", name);
        Installer.CheckPath(path);
        try
        {
            using var archive = ZipFile.OpenRead(path);
            var entries = archive.Entries.Where(e => e.FullName == "fabric.mod.json").Take(2).ToArray();
            if (entries.Length != 1 || entries[0].Length is <= 0 or > 1_048_576)
                throw new InvalidDataException("Expected one bounded fabric.mod.json.");
            using var stream = entries[0].Open();
            var data = new byte[(int)entries[0].Length];
            stream.ReadExactly(data);
            if (stream.ReadByte() != -1) throw new InvalidDataException("Incorrect Fabric metadata length.");
            using var doc = JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var meta = doc.RootElement;
            if (RequiredString(meta, "id", id) != id)
                throw new InvalidDataException($"The archive is not the expected mod {id}.");
            if (meta.TryGetProperty("schemaVersion", out var schema)
                && (schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out int n) || n != 1))
                throw new InvalidDataException("Unsupported Fabric metadata schema.");
            if (meta.TryGetProperty("environment", out _) && RequiredString(meta, "environment", id) is not ("*" or "client"))
                throw new InvalidDataException("The selected build cannot run on the client.");
            return meta.Clone();
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException)
        {
            throw new InvalidDataException($"Cannot verify {id} ({name}): {ex.Message}", ex);
        }
    }

    static void Check(string id, JsonElement rules, Dictionary<string, string> versions, bool breaks)
    {
        if (rules.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"Invalid dependency declarations for {id}.");
        foreach (var rule in rules.EnumerateObject())
        {
            // The curated installation does not include this optional companion.
            if (breaks && id == "polytone" && rule.Name == "nautilus_studio") continue;
            if (!versions.TryGetValue(rule.Name, out var actual))
                throw new InvalidDataException($"{id} declares an unreviewed {(breaks ? "incompatibility" : "dependency")} with {rule.Name}.");
            try
            {
                if (Matches(actual, rule.Value) == breaks)
                    throw new InvalidDataException($"{id} {(breaks ? "conflicts with" : "requires")} {rule.Name} {rule.Value}. Selected {actual}.");
            }
            catch (FormatException ex)
            {
                throw new InvalidDataException($"Cannot verify {id}'s Fabric rule for {rule.Name}.", ex);
            }
        }
    }

    // Fabric combines alternatives in arrays with OR, terms in each string with AND.
    // Evaluate every term to reject unsupported syntax even in another alternative.
    static bool Matches(string current, JsonElement predicate)
    {
        JsonElement[] alternatives = predicate.ValueKind switch
        {
            JsonValueKind.String => [predicate],
            JsonValueKind.Array when predicate.GetArrayLength() is > 0 and <= 128 => [.. predicate.EnumerateArray()],
            _ => throw new FormatException()
        };
        bool matches = false;
        foreach (var alternative in alternatives)
        {
            if (alternative.ValueKind != JsonValueKind.String || alternative.GetString() is not { Length: > 0 and <= 512 } value)
                throw new FormatException();
            var terms = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (terms.Length == 0) throw new FormatException();
            bool all = true;
            foreach (var term in terms) all &= MatchTerm(current, term);
            matches |= all;
        }
        return matches;
    }

    static readonly Regex Wildcard = new(@"\A([0-9]+(?:\.[0-9]+)?)(?:\.[xX*])+\z", RegexOptions.NonBacktracking);
    static readonly Regex Numeric = new(@"\A([0-9]+(?:\.[0-9]+)*)(-(?:[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z",
        RegexOptions.NonBacktracking);

    // Fabric Loader's VersionPredicateParser and VersionComparisonOperator:
    // "~" fixes major/minor, "^" fixes major, build metadata does not affect order.
    static bool MatchTerm(string current, string term)
    {
        if (term == "*") return true;
        var op = term.StartsWith(">=", StringComparison.Ordinal) || term.StartsWith("<=", StringComparison.Ordinal)
            ? term[..2] : term[0] is '>' or '<' or '=' or '~' or '^' ? term[..1] : "";
        var wanted = term[op.Length..];
        var wildcard = Wildcard.Match(wanted);
        if (wildcard.Success)
        {
            if (op is not ("" or "=")) throw new FormatException();
            wanted = wildcard.Groups[1].Value + "-"; // include pre-releases within the prefix
            op = wanted.Contains('.') ? "~" : "^";
        }
        var a = Parse(current);
        var b = Parse(wanted);
        int cmp = 0;
        for (int i = 0; i < Math.Max(a.Parts.Length, b.Parts.Length) && cmp == 0; i++)
            cmp = a.Parts.ElementAtOrDefault(i).CompareTo(b.Parts.ElementAtOrDefault(i));
        if (cmp == 0) cmp = ComparePrereleases(a.Pre, b.Pre);
        return op switch
        {
            "" or "=" => cmp == 0, ">" => cmp > 0, ">=" => cmp >= 0, "<" => cmp < 0, "<=" => cmp <= 0,
            "^" => cmp >= 0 && a.Parts[0] == b.Parts[0],
            "~" => cmp >= 0 && a.Parts[0] == b.Parts[0] && a.Parts.ElementAtOrDefault(1) == b.Parts.ElementAtOrDefault(1),
            _ => throw new FormatException()
        };
    }

    static (int[] Parts, string? Pre) Parse(string text)
    {
        var match = Numeric.Match(text);
        if (!match.Success) throw new FormatException();
        int[] parts = match.Groups[1].Value.Split('.').Select(n =>
            int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : throw new FormatException()).ToArray();
        return (parts, match.Groups[2].Success ? match.Groups[2].Value[1..] : null);
    }

    static int ComparePrereleases(string? a, string? b)
    {
        if (a == b) return 0;
        if (a == null || b == null) return a == null ? 1 : -1;
        var left = a.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var right = b.Split('.', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < Math.Min(left.Length, right.Length); i++)
        {
            var x = left[i];
            var y = right[i];
            bool nx = x.All(char.IsAsciiDigit), ny = y.All(char.IsAsciiDigit);
            if (nx != ny) return nx ? -1 : 1;
            if (nx && x.Length != y.Length) return x.Length.CompareTo(y.Length);
            if (x != y) return string.CompareOrdinal(x, y);
        }
        return left.Length.CompareTo(right.Length);
    }
}
