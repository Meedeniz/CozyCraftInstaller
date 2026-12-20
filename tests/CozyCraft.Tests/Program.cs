using CozyCraft.Core;

var catalog = Catalog.Load();
var pinned = Catalog.Read<PackageLock>("pack.lock.json");
if (args.Contains("--live"))
{
    var scan = await Providers.Check(catalog, null, default, pinned);
    Console.WriteLine($"Latest {scan.LatestMinecraft}, selected {scan.Current?.Lock.Minecraft}");
    foreach (var reason in scan.Reasons) Console.WriteLine(reason);
    var plan = scan.Pinned ?? throw new Exception("Could not reproduce the reference lock.");
    Console.WriteLine($"{plan.Lock.Minecraft}, Fabric {plan.Lock.Fabric}, {plan.Lock.Files.Length} files, {plan.Lock.Files.Count(f => f.Download == null)} embedded dependencies");
    var root = Directory.CreateTempSubdirectory("CozyCraft-").FullName;
    try
    {
        File.WriteAllText(Path.Combine(root,"launcher_profiles.json"), "{\"profiles\":{}}");
        await Installer.Install(root, catalog, plan, true, new Progress<string>(Console.WriteLine), default);
        Console.WriteLine("PASS isolated live installation");
    }
    finally { Directory.Delete(root, true); }
    return;
}
if (args.Contains("--resolve"))
{
    Console.WriteLine(Launcher.Describe(Launcher.DefaultRoot));
    var scan = await Providers.CheckSources(catalog, new Progress<string>(Console.WriteLine), default, null, Providers.Downloads);
    var plan = scan.Current ?? throw new Exception(string.Join(", ", scan.Reasons));
    foreach (var f in plan.Lock.Files)
    {
        var c = catalog.All.Single(c => c.ProjectId == f.ProjectId);
        if (f.VersionId != c.VersionId || f.Sha512 != c.Sha512)
            Console.WriteLine($"Changed: {c.Name} {c.VersionId} -> {f.VersionId}");
    }
    File.WriteAllText("catalog/pack.lock.json", plan.Lock.Serialize() + "\n");
    return;
}

if (args.Length != 0) throw new ArgumentException("Supported flags are --live and --resolve.");
void Check(bool ok, string description)
{
    if (!ok) throw new Exception(description);
    Console.WriteLine("PASS " + description);
}
Check(pinned.PackageVersion == catalog.PackageVersion && pinned.Files.Length == 36 && catalog.All.All(c => pinned.Files.Any(f =>
    f.ProjectId == c.ProjectId && f.VersionId == c.VersionId && f.Sha512 == c.Sha512)),
    "All 34 requested items, Fabric Language Kotlin and Polytone have matching pins");
foreach (var f in pinned.Files) Installer.Authorize(catalog.All.Single(c => c.ProjectId == f.ProjectId), f);
var effects = pinned.Files.Single(f => f.ProjectId == "ZyZknBVG");
var polytone = pinned.Files.Single(f => f.ProjectId == "3qAYkBMB");
Check(effects.Channel == "beta" && effects.Edges.Any(d => d.ProjectId == polytone.ProjectId && !d.Incompatible)
    && polytone.Channel == "beta" && polytone.Edges.Any(d => d.ProjectId == "P7dR8mSH" && !d.Incompatible)
    && pinned.Files.Single(f => f.ProjectId == "uBBepXuH").Channel == "release"
    && pinned.Files.Count(f => f.Download == null) == 3, "Animated Items and VFX+ with Polytone and Fabric API");
var physics = pinned.Files.Single(f => f.ProjectId == "aT8BzaOj");
Check(physics.Channel == "release" && physics.VersionId == "dPCINVjI" &&
    physics.FileName == "ItemPhysic_FABRIC_v1.8.18_mc26.3.jar" && physics.Download != null &&
    !pinned.Files.Any(f => f.ProjectId == "OuyCgP8t") &&
    physics.Edges.Where(e => !e.Incompatible).Select(e => e.ProjectId).ToHashSet().SetEquals(["P7dR8mSH", "OsZiaDHq"]),
    "ItemPhysic Full release with Fabric API and CreativeCore, no Lite edition");
Check(!Providers.MeetsCreativeCoreMinimum("2.14.21") && Providers.MeetsCreativeCoreMinimum("2.14.22") &&
    Providers.MeetsCreativeCoreMinimum(pinned.Files.Single(f => f.ProjectId == "OsZiaDHq").Version) &&
    Version.Parse(pinned.Fabric) >= new Version(0, 19, 5),
    "ItemPhysic Full minimum CreativeCore and Fabric Loader versions");
var a = pinned.Files[0] with { Edges = [] };
var b = pinned.Files[1] with { Edges = [new(a.ProjectId, a.VersionId)] };
Check(!Providers.MeetsFabricApiMinimum("0.162.0+26.3") && Providers.MeetsFabricApiMinimum("0.170.0+26.3"),
    "Fabric API satisfies Cinematic Interactions and Hands-On Delight");
Check(pinned.Minecraft == "26.3" && !pinned.Files.Any(f => f.ProjectId == "vXV0SE04") &&
    pinned.Files.Single(f => f.ProjectId == "1743441").Edges.Any(e => e.ProjectId == "P7dR8mSH") &&
    pinned.Files.Single(f => f.ProjectId == "akw8BJFr").Edges.Any(e => e.ProjectId == "pyljrXOa"),
    "Cinematic Interactions replaces Hands-On Vanilla and Hands-On Delight retains Diegesis");
Check(Installer.GameDir("test", "26.4") != Installer.GameDir("test", "26.3"), "Separate release folders");
foreach (string invalid in new[] { "../26.4", "26.2", "26.4-rc1", "26.4.0/../saves", "26.3\n" })
{
    try { Installer.GameDir("test", invalid); throw new Exception("Unexpected game version allowed."); }
    catch (InvalidDataException) { }
}
var sample = new Catalog(catalog.PackageVersion, catalog.Components[..2], []);
Dictionary<string,Candidate[]> index = new()
{
    [a.ProjectId] = [new(a with {VersionId = "newer"}, ["26.4", "26.3"]), new(a, ["26.3"])],
    [b.ProjectId] = [new(b with {Channel = "beta"}, ["26.4"]), new(b, ["26.3"])]
};
var games = new[] { "26.4", "26.3" };
Check(games.First(g => Solver.Resolve(sample, index, g, false).Files != null) == "26.3",
    "Newest common release excludes beta builds");
Check(Solver.Resolve(sample, index, "26.3", false).Files?.First().VersionId == a.VersionId,
    "Iris-style exact dependency overrides newest file");
index[b.ProjectId] = [new(b with {Edges = [new(a.ProjectId, null, true)]}, ["26.3"])];
Check(Solver.Resolve(sample, index, "26.3", false).Files == null, "Conflicting dependency blocked");
index[b.ProjectId] = [new(b with {Edges = [new("unknown")]}, ["26.3"])];
Check(Solver.Resolve(sample, index, "26.3", false).Reasons[0].Contains("unknown"),
    "Required project outside reviewed catalog blocked");
foreach (var tampered in new[] { a with {Download = "https://cdn.modrinth.com.example.org/a.jar"},
    a with {FileName = "../outside.jar"}, a with {FileName = "con.jar"} })
{
    try { Installer.Authorize(catalog.Components[0], tampered); throw new Exception("Allowed an unsafe file."); }
    catch (InvalidDataException) { Check(true, "Rejected untrusted source or filename"); }
}
Comparison.Run();
FootstepTests.Run();
FabricRequirementTests.Run();
await SettingsVersionTests.Run();
await ReleaseTransition.Run();
await Integration.Run();
Console.WriteLine("All offline checks passed.");
