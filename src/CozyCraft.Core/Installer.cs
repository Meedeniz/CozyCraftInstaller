using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CozyCraft.Core;

public static class Installer
{
    const string LockFile = "cozycraft.lock.json";
    const long MaxFile = 256L * 1024 * 1024;
    public static string GameDir(string root, string minecraft)
    {
        if (!Catalog.Supported(minecraft))
            throw new InvalidDataException("Invalid or unsupported Minecraft release.");
        return Path.Combine(root, "CozyCraft", "instances", minecraft);
    }

    static string Relative(Component c, Artifact file)
    {
        string folder = c.Type switch
        {
            "mod" => "mods", "resourcepack" => "resourcepacks", "shader" => "shaderpacks",
            _ => throw new InvalidDataException("Unknown content type.")
        };
        string name = file.FileName;
        if (string.IsNullOrWhiteSpace(name) || name.Length > 172 || name.Trim() != name ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny(['\\', '/', ':']) >= 0 ||
            !name.EndsWith(c.Type == "mod" ? ".jar" : ".zip", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(name, @"^(con|prn|nul|aux|com\d|lpt\d)\s*\.", RegexOptions.IgnoreCase))
            throw new InvalidDataException($"Unsafe filename for {c.Name}.");
        return folder + "/" + name;
    }

    internal static void Authorize(Component c, Artifact f)
    {
        Relative(c, f);
        if (!Regex.IsMatch(f.Sha512, @"\A[0-9a-fA-F]{128}\z") || c.ProjectId != f.ProjectId ||
            !Regex.IsMatch(f.VersionId, @"\A[a-zA-Z0-9]+\z"))
            throw new InvalidDataException($"Invalid metadata for {c.Name}.");
        if (c.Policy == "bundled" && c.Provider == "curseforge" && f.Download == null &&
            c.ProjectId is "1757481" or "1869941" or "1743441" && c.Size > 0 && c.Size == f.Size &&
            f.Sha512 == c.Sha512 && f.VersionId == c.VersionId && f.FileName == c.FileName) return;
        if (c.Policy != "auto" || c.Provider != "modrinth" || f.Size is <= 0 or > MaxFile ||
            !Uri.TryCreate(f.Download, UriKind.Absolute, out var u) || u.Scheme != "https" ||
            u.Host != "cdn.modrinth.com" || !u.IsDefaultPort || u.UserInfo.Length > 0 ||
            !u.AbsolutePath.StartsWith($"/data/{c.ProjectId}/versions/{f.VersionId}/", StringComparison.Ordinal))
            throw new InvalidDataException("Automatic download denied for " + c.Name + ".");
    }

    internal static void CheckPath(string path)
    {
        for (string? p = Path.GetFullPath(path); p != null; p = Path.GetDirectoryName(p))
        {
            try
            {
                if ((File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Cannot install through a link or junction: " + p);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    public static bool Matches(string path, Artifact file)
    {
        if (!File.Exists(path) || new FileInfo(path).Length > MaxFile) return false;
        using var s = File.OpenRead(path);
        if (file.Size != 0 && s.Length != file.Size) return false;
        return Convert.ToHexString(SHA512.HashData(s)).Equals(file.Sha512, StringComparison.OrdinalIgnoreCase);
    }

    internal static async Task Transfer(Stream source, string destination, Artifact file, CancellationToken token)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
        await using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        byte[] buffer = new byte[81920];
        long size = 0;
        while (true)
        {
            int read = await source.ReadAsync(buffer, token);
            if (read == 0) break;
            size += read;
            if (size > MaxFile || file.Size > 0 && size > file.Size) throw new InvalidDataException("Unexpected file size.");
            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), token);
        }
        if (size == 0 || file.Size > 0 && size != file.Size ||
            !CryptographicOperations.FixedTimeEquals(
                hash.GetHashAndReset(), Convert.FromHexString(file.Sha512)))
            throw new InvalidDataException("Checksum or size mismatch for " + file.FileName + ".");
        await target.FlushAsync(token);
    }

    static async Task Stage(string path, Artifact file, HttpClient client, CancellationToken token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (file.Download == null)
        {
            await using var local = Bundle.Open(file);
            await Transfer(local, path, file, token);
        }
        else
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            using var response = await client.GetAsync(file.Download, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            await using var content = await response.Content.ReadAsStreamAsync(timeout.Token);
            await Transfer(content, path, file, timeout.Token);
        }
        // Never extract untrusted entries. Inspect only the metadata required by the preset.
        using var archive = ZipFile.OpenRead(path);
        if (archive.Entries.Count == 0 || archive.Entries.Any(e => e.FullName.StartsWith('/') ||
            e.FullName.Contains('\\') || e.FullName.Contains(':') || e.FullName.Split('/').Contains("..")))
            throw new InvalidDataException("Unsafe archive: " + file.FileName);
    }

    public static async Task Install(string root, Catalog catalog, Plan plan,
        bool allowBeta, IProgress<string>? progress, CancellationToken token, HttpClient? client = null)
    {
        var pack = plan.Lock;
        if (pack.HasBeta && !allowBeta || pack.Files.Any(f => f.Channel is not ("release" or "beta")) ||
            pack.PackageVersion != catalog.PackageVersion || Providers.ProfileHash(plan.Profile) != pack.ProfileSha256)
            throw new InvalidDataException("The selected installation plan changed or includes an unsupported channel.");
        var components = catalog.All.ToDictionary(c => c.ProjectId);
        var chosen = pack.Files.ToDictionary(f => f.ProjectId);
        if (catalog.All.Any(c => c.Required && !chosen.ContainsKey(c.ProjectId)))
            throw new InvalidDataException("A required component is missing.");
        foreach (var f in pack.Files)
        {
            var c = components[f.ProjectId];
            Authorize(c, f);
            if (f.Edges.Any(e => (chosen.TryGetValue(e.ProjectId, out var dep) &&
                (e.VersionId == null || e.VersionId == dep.VersionId)) == e.Incompatible))
                throw new InvalidDataException("Dependency conflict for " + c.Name);
        }
        Launcher.ValidateFabric(plan.Profile, pack.Minecraft, pack.Fabric);
        Bundle.Verify(catalog, pack);
        Launcher.Validate(root);
        string game = GameDir(root, pack.Minecraft), managed = Path.Combine(root, "CozyCraft");
        CheckPath(game);
        Directory.CreateDirectory(managed);
        using var gate = new FileStream(Path.Combine(managed, ".installing"), FileMode.CreateNew,
            FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        string stamp = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}";
        string stage = Path.Combine(managed, "stage-" + stamp);
        string backup = Path.Combine(managed, "backups", pack.Minecraft, stamp);
        CheckPath(stage);
        CheckPath(backup);
        var comparer = StringComparer.OrdinalIgnoreCase;
        string Rel(Artifact f) => Relative(components[f.ProjectId], f);
        var paths = pack.Files.ToDictionary(Rel, comparer);
        var old = new Dictionary<string,Artifact>(comparer);
        var settings = PackSettings.ManagedFiles(chosen["HVnmMxH1"].FileName).Append(Bundle.NoticesFile).ToArray();
        string lockPath = Path.Combine(game, LockFile);
        CheckPath(lockPath);
        static string? Digest(string path) => File.Exists(path) ?
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) : null;
        bool existing = Directory.Exists(game);
        Dictionary<string,string?> snapshots = new(comparer);
        if (existing)
        {
            if (!File.Exists(lockPath) || new FileInfo(lockPath).Length > 4_000_000)
                throw new IOException("The destination is not a managed CozyCraft installation.");
            byte[] previousLock = File.ReadAllBytes(lockPath);
            snapshots.Add(LockFile, Convert.ToHexString(SHA256.HashData(previousLock)));
            var prior = JsonSerializer.Deserialize<PackageLock>(previousLock, Catalog.Json);
            if (prior?.Minecraft != pack.Minecraft || prior.Files.Length == 0)
                throw new IOException("The installed lock is invalid.");
            foreach (var f in prior.Files)
            {
                // Retire only the known Hands-On Vanilla artifact owned by an older
                // CozyCraft lock. It joins the same backup and rollback as updates.
                var rel = f.ProjectId == "vXV0SE04" && f.VersionId == "UXNAkaIS" &&
                    f.FileName == "handson_vanilla-fabric-26.3-1.5.0.jar"
                    ? "mods/" + f.FileName : Rel(f);
                string p = Path.Combine(game, rel);
                CheckPath(p);
                if (File.Exists(p) && !Matches(p, f)) throw new IOException("A managed file was modified. Move it aside first: " + rel);
                old.Add(rel, f);
            }
        }
        foreach (var relative in paths.Keys.Concat(settings))
        {
            string target = Path.Combine(game, relative);
            CheckPath(target);
            if (settings.Contains(relative))
            {
                if (File.Exists(target) && new FileInfo(target).Length > 4_000_000)
                    throw new IOException("Unexpectedly large settings file: " + relative);
                snapshots.Add(relative, Digest(target));
            }
            if (paths.ContainsKey(relative) && !old.ContainsKey(relative) && File.Exists(target))
                throw new IOException("An unmanaged file already exists: " + relative);
        }
        Directory.CreateDirectory(stage);
        try
        {
            int completed = 0;
            await Parallel.ForEachAsync(paths, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 4 },
                async (pair, ct) =>
                {
                    try
                    {
                        var dest = Path.Combine(stage, pair.Key);
                        if (old.ContainsKey(pair.Key) && Matches(Path.Combine(game, pair.Key), pair.Value))
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                            File.Copy(Path.Combine(game, pair.Key), dest);
                        }
                        else await Stage(dest, pair.Value, client ?? Providers.Downloads, ct);
                        if (!Matches(dest, pair.Value)) throw new IOException("Staged copy failed verification.");
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    { throw new IOException($"{components[pair.Value.ProjectId].Name} — {e.Message}", e); }
                    progress?.Report($"Verified {Interlocked.Increment(ref completed)} of {paths.Count}   ·   {components[pair.Value.ProjectId].Name}");
                });
            progress?.Report("Applying game, sound and mod settings…");
            foreach (var rel in settings)
            {
                if (!File.Exists(Path.Combine(game, rel))) continue;
                string dest = Path.Combine(stage, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(Path.Combine(game, rel), dest);
            }
            var (dataVersion, javaMajor) = await MinecraftSettingsVersion.Get(pack.Minecraft,
                client ?? Providers.Downloads, token);
            FabricRequirements.Verify(stage, pack, javaMajor);
            PackSettings.Apply(stage, pack.Minecraft, chosen["HVnmMxH1"].FileName,
                chosen["50dA9Sha"].FileName, chosen["405SacPR"].FileName,
                chosen["uBBepXuH"].FileName, chosen["ZyZknBVG"].FileName, dataVersion,
                old.Values.Where(f => f.ProjectId is "50dA9Sha" or "405SacPR" or "uBBepXuH" or "ZyZknBVG")
                    .Select(f => f.FileName));
            await File.WriteAllTextAsync(Path.Combine(stage, Bundle.NoticesFile), Bundle.Notices, token);
            await File.WriteAllTextAsync(Path.Combine(stage, LockFile), pack.Serialize(), token);
            Launcher.Validate(root);
            token.ThrowIfCancellationRequested();
            progress?.Report("Saving the CozyCraft profile…");
            // Cancellation stops here. Only managed files participate in the short commit.
            // No traversal or copying of world folders, even during rollback.
            void Register() => Launcher.Register(root, game, pack.Minecraft, pack.Fabric, plan.Profile);
            if (!existing)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(game)!);
                Directory.Move(stage, game);
                try { Register(); }
                catch { Directory.Move(game, stage); throw; }
            }
            else
            {
                var undo = new Stack<Action>();
                try
                {
                    foreach (var rel in old.Keys.Union(paths.Keys, comparer).Concat(settings).Append(LockFile))
                    {
                        string target = Path.Combine(game, rel), src = Path.Combine(stage, rel), saved = Path.Combine(backup, rel);
                        CheckPath(target);
                        CheckPath(saved);
                        if (paths.ContainsKey(rel) && !old.ContainsKey(rel) && File.Exists(target) ||
                            snapshots.TryGetValue(rel, out var digest) && Digest(target) != digest)
                            throw new IOException("Destination changed during setup: " + rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (File.Exists(target))
                        {
                            if (old.TryGetValue(rel, out var previous) && !Matches(target, previous))
                                throw new IOException("File changed during setup: " + rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
                            File.Move(target, saved);
                            undo.Push(() => File.Move(saved, target));
                        }
                        if (!File.Exists(src)) continue;
                        File.Move(src, target);
                        undo.Push(() => File.Move(target, src));
                    }
                    Register();
                }
                catch
                {
                    List<Exception> failures = [];
                    while (undo.TryPop(out var action))
                        try { action(); } catch (Exception ex) { failures.Add(ex); }
                    if (failures.Count != 0) throw new AggregateException($"Restore the previous files from {backup}", failures);
                    throw;
                }
            }
        }
        finally
        {
            try { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { progress?.Report("Could not remove temporary directory " + stage); }
        }
    }
}
