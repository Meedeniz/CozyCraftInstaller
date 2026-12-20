using CozyCraft.Core;

namespace CozyCraft.Setup;

public partial class MainWindow
{
    sealed record Listing(string Version, string Channel, string Minecraft, string Checked, string Url);
    readonly Dictionary<string, Listing> snapshots = Catalog.Read<Dictionary<string, Listing>>("curseforge-releases.json");

    record ProjectRow(Component Project)
    {
        public string Name => Project.Name;
        public string Category => Project.Category;
        public string Reference => WithChannel(Project.Version, Project.Channel);
        public string Hint => $"{Project.Author}\n{Project.License}\n{Project.Url}";
    }

    sealed record VersionRow(Component Project, string Compatible, string Latest, string Selected,
        string? Source, string FileName) : ProjectRow(Project);

    static string WithChannel(string number, string? channel) => channel == "beta" ? number + " (beta)" : number;

    void ShowVersions(PackageLock pack)
    {
        var components = catalog.All.ToDictionary(x => x.ProjectId);
        FileList.Columns[1].Header = "Compatible · " + pack.Minecraft;
        FileList.ItemsSource = pack.Files.Select(file =>
        {
            var comparison = scan!.Comparisons.GetValueOrDefault(file.ProjectId);
            var match = UsePins.IsChecked == true ? comparison?.Bundled : comparison?.Compatible;
            var latest = comparison?.Latest;
            var saved = file.Download == null ? snapshots.GetValueOrDefault(file.ProjectId) : null;
            var newest = latest?.NewestMinecraft ?? saved?.Minecraft;
            string? hint = saved != null ? $"CurseForge listing checked {saved.Checked}\n{saved.Url}" :
                latest != null ? $"Published {latest.Published:yyyy-MM-dd} · {latest.Channel}\nMinecraft {string.Join(", ", latest.GameVersions)}"
                : comparison?.Note;
            string published = WithChannel(latest?.Version ?? saved?.Version ?? "Unavailable",
                latest?.Channel ?? saved?.Channel);
            if (newest != null) published += $"\nMC {newest}" + (saved == null ? "" : " (saved)");
            return new VersionRow(components[file.ProjectId],
                WithChannel(match?.Version ?? file.Version, match?.Channel ?? file.Channel),
                published, WithChannel(file.Version, file.Channel) + (file.Download == null ? "\nIncluded" : ""),
                hint, file.FileName);
        }).ToArray();
        if (FileList.Items.Count > 0) FileList.ScrollIntoView(FileList.Items[0]);
    }
}
