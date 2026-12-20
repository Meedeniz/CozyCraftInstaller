using System.Security.Cryptography;

namespace CozyCraft.Core;

public static class Bundle
{
    internal const string NoticesFile = "CozyCraft-ThirdPartyNotices.txt";

    public static void VerifyStartup()
    {
        var catalog = Catalog.Load();
        var reference = Catalog.Read<PackageLock>("pack.lock.json");
        Verify(catalog, reference);
        if (reference.PackageVersion != catalog.PackageVersion || reference.Files.Length != catalog.All.Length)
            throw new InvalidDataException("Invalid reference inventory.");
    }

    public static string Notices
    {
        get
        {
            using var stream = typeof(Bundle).Assembly.GetManifestResourceStream("ThirdPartyNotices.txt")
                ?? throw new InvalidDataException("Third-party notices are missing.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }
    }

    internal static Stream Open(Artifact f) => typeof(Bundle).Assembly.GetManifestResourceStream(
        $"bundled.{f.ProjectId}.{f.VersionId}.jar") ??
        throw new InvalidDataException($"Missing installer resource for {f.FileName}. Obtain a complete copy of Setup.");

    public static void Verify(Catalog catalog, PackageLock plan)
    {
        var included = plan.Files.Where(f => f.Download == null).ToArray();
        var approved = catalog.Components.Where(c => c.Provider == "curseforge").Select(c => c.ProjectId).ToHashSet();
        if (!Catalog.Supported(plan.Minecraft) || approved.Count != 3 || included.Length != 3 ||
            approved.Any(id => plan.Files.Count(f => f.ProjectId == id) != 1) ||
            included.Any(f => !approved.Contains(f.ProjectId) ||
                !catalog.Components.Single(c => c.ProjectId == f.ProjectId).GameVersions.Contains(plan.Minecraft)))
            throw new InvalidDataException("Incorrect set of bundled dependencies.");
        foreach (var f in included)
        {
            var c = catalog.Components.Single(c => c.ProjectId == f.ProjectId);
            Installer.Authorize(c, f);
            using var contents = Open(f);
            if (contents.Length != f.Size || !CryptographicOperations.FixedTimeEquals(
                SHA512.HashData(contents), Convert.FromHexString(c.Sha512)))
                throw new InvalidDataException($"Corrupt installer resource for {c.Name}. Obtain a complete copy of Setup.");
        }
        if (!Notices.Contains("Required Notice: Copyright (c) 2026 DuffoPuffo") || !Notices.Contains("MIT License")
            || !Notices.Contains("Southware") || !Notices.Contains("RDiamonds"))
            throw new InvalidDataException("Incomplete third-party notices.");
    }
}
