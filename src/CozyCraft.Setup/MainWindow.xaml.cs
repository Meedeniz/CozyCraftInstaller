using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using CozyCraft.Core;
using Component = CozyCraft.Core.Component;

namespace CozyCraft.Setup;

public partial class MainWindow : Window
{
    readonly Catalog catalog = Catalog.Load();
    readonly PackageLock reference = Catalog.Read<PackageLock>("pack.lock.json");
    readonly string root;

    Scan? scan;
    Plan? selected;
    CancellationTokenSource? active;
    bool updating;

    public MainWindow() : this(Launcher.DefaultRoot) { }

    internal MainWindow(string launcherRoot)
    {
        root = launcherRoot;
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 10);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 10);
        NoticeText.Text = Bundle.Notices;
        SourceStatus.Text = "Three bundled CurseForge mods support Minecraft 26.3. Setup checks the other files on Modrinth.";
        int Count(string type) => catalog.All.Count(c => c.Type == type);
        ContentCount.Text = $"{Count("mod")} mods  ·  {Count("resourcepack")} resource packs  ·  {Count("shader")} shader";
        Contents.ItemsSource = catalog.All.Select(c => new ProjectRow(c)).ToArray();
        Review.SizeChanged += (_, _) => FileList.Height = Math.Max(165, Review.ActualHeight - 226);
    }

    void VisitPage(object sender, RoutedEventArgs e)
    {
        if (sender is not Hyperlink { Tag: Component c }) return;
        try
        {
            var uri = new Uri(c.Url);
            if (uri.Scheme == "https" && uri.Host is "modrinth.com" or "www.curseforge.com")
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) { Error(ex.Message); }
    }

    void DismissSetup(object sender, RoutedEventArgs e) => Close();

    void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        if (active == null) Close();
        else if (Next.IsEnabled) NextStep(sender, e);
    }

    void Error(string message) => MessageBox.Show(this, message, "CozyCraft Setup", MessageBoxButton.OK, MessageBoxImage.Warning);

    async void NextStep(object sender, RoutedEventArgs e)
    {
        if (active != null) { active.Cancel(); Next.IsEnabled = false; return; }
        bool checking = Home.IsVisible;
        if (!checking && selected == null) return;
        using var cts = new CancellationTokenSource();
        active = cts;
        Home.Visibility = Review.Visibility = Back.Visibility = Dismiss.Visibility = Visibility.Collapsed;
        Busy.Visibility = Visibility.Visible;
        TaskTitle.Text = checking ? "Checking compatibility" : "Installing CozyCraft";
        Activity.Text = checking ? "Contacting the official providers…" : "Preparing a separate game directory…";
        Foot.Text = checking ? "No files will be installed during the check." : "Keep Minecraft and its launcher closed.";
        Next.Content = "Cancel";
        Next.IsDefault = false;
        var progress = new Progress<string>(text =>
        {
            if (active != cts) return;
            Activity.Text = text;
            if (text == "Saving the CozyCraft profile…") Next.IsEnabled = false;
        });
        bool done = false;
        try
        {
            if (checking)
            {
                scan = await Task.Run(() => Providers.Check(catalog, progress, cts.Token, reference));
                cts.Token.ThrowIfCancellationRequested();
                ShowResults(scan);
                checking = false;
            }
            else
            {
                var plan = selected!;
                await Task.Run(() => Installer.Install(root, catalog, plan, true, progress, cts.Token));
                done = true;
            }
        }
        catch (OperationCanceledException)
        {
            if (!cts.IsCancellationRequested) Error("The connection timed out. Check your network and try again.");
        }
        catch (Exception ex) { Error(ex.Message); }
        finally
        {
            active = null;
            Busy.Visibility = Visibility.Collapsed;
            Dismiss.Visibility = Visibility.Visible;
            Next.IsEnabled = Next.IsDefault = true;
        }
        if (done)
        {
            MessageBox.Show(this, "You can launch CozyCraft from the Installations tab.",
                "Installation complete", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
        }
        else if (checking) GoBack(sender,e);
        else
        {
            Review.Visibility = Back.Visibility = Visibility.Visible;
            Next.IsDefault = false;
            UpdateAction();
        }
    }

    void ShowResults(Scan result)
    {
        ResultHeading.Text = result.Current == null ? "Installation unavailable" : "Ready to install";
        LatestLabel.Text = result.LatestMinecraft ?? "Unavailable";
        ComparisonNote.Text = "Latest published includes betas and backports. Saved CurseForge listings are dated 20 Dec 2026.";
        SkippedList.Text = string.Join("\n\n", result.Reasons);
        RejectedVersions.IsExpanded = false;
        RejectedVersions.Visibility = result.Reasons.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        updating = true;
        UsePins.IsChecked = false;
        UsePins.Visibility = result.Pinned != null && !result.Pinned.Lock.SameFiles(result.Current?.Lock)
            ? Visibility.Visible : Visibility.Collapsed;
        updating = false;
        RenderPlan();
        Review.ScrollToTop();
    }

    void PinsChanged(object sender, RoutedEventArgs e)
    {
        if (updating) return;
        RenderPlan();
    }

    void RenderPlan()
    {
        selected = UsePins.IsChecked == true ? scan?.Pinned : scan?.Current;
        var pack = selected?.Lock;
        Summary.Text = pack == null ? "No Minecraft release matches all required files."
            : UsePins.IsChecked == true ? "The reference installation uses the verified Minecraft 26.3 files."
            : $"Minecraft {pack.Minecraft} matches all required files. The three bundled mods are checked against the installer’s reference files.";
        MatchLabel.Text = pack?.Minecraft ?? "—";
        LoaderLabel.Text = pack?.Fabric ?? "—";
        Blockers.Visibility = pack == null ? Visibility.Visible : Visibility.Collapsed;
        PlanPanel.Visibility = pack != null ? Visibility.Visible : Visibility.Collapsed;
        if (pack == null)
        {
            Blockers.Text = string.Join("\n\n", scan?.Reasons ?? []);
            UpdateAction();
            return;
        }
        BetaBox.Visibility = pack.HasBeta ? Visibility.Visible : Visibility.Collapsed;
        var byId = catalog.All.ToDictionary(c => c.ProjectId);
        Betas.Text = string.Join(", ", pack.Files.Where(f => f.Channel == "beta").Select(f => byId[f.ProjectId].Name));
        var dir = Installer.GameDir(root, pack.Minecraft);
        string operation = Directory.Exists(dir) ? "Back up managed files and update" : "Create";
        Location.Text = @"%APPDATA%\.minecraft\CozyCraft\instances\" + pack.Minecraft;
        Location.ToolTip = dir;
        PlanDetails.Text = $"{operation} CozyCraft {pack.Minecraft}. Verify {pack.Files.Length} files " +
            $"({pack.Files.Count(f => f.Download != null)} downloads, {pack.Files.Where(f => f.Download != null).Sum(x => x.Size) / 1048576d:0.#} MiB, {pack.Files.Count(f => f.Download == null)} included). " +
            "Set up textures and shaders, borderless fullscreen, quieter footsteps and no Narrator prompt. Your worlds stay in place.";
        if (Providers.NeedsClientCheck(pack.Minecraft))
            PlanDetails.Text += " Setup will also verify Mojang’s client in memory to check the settings format (up to 128 MiB).";
        ShowVersions(pack);
        UpdateAction();
    }

    void UpdateAction()
    {
        if (active != null) return;
        Next.Content = "Download & install";
        Next.IsEnabled = selected != null;
        Foot.Text = selected == null ? "Check the missing requirements above."
            : "Close Minecraft and its launcher before installing.";
    }
    void GoBack(object sender, RoutedEventArgs e)
    {
        Back.Visibility = Review.Visibility = Visibility.Collapsed;
        Home.Visibility = Visibility.Visible;
        Next.IsEnabled = true;
        Next.IsDefault = true;
        Next.Content = "Check compatibility";
        Foot.Text = "Click a name to open its official page.";
        Foot.Margin = new(0,0,10,0);
    }
    void WindowClosing(object? sender, CancelEventArgs e)
    {
        if (active == null) return;
        e.Cancel = true;
        active.Cancel();
    }

    // Exercise the same plan, button state and embedded resources as an interactive
    // installation. App only calls this with an internally created temporary root.
    internal async Task VerifyInstallation()
    {
        scan = await Providers.Check(catalog, null, default, reference);
        ShowResults(scan);
        var plan = selected ?? throw new InvalidDataException("No matching plan.");
        var displayed = Contents.Items.Cast<ProjectRow>().Select(r => r.Project.ProjectId);
        if (!displayed.SequenceEqual(catalog.All.Select(c => c.ProjectId)) ||
            !FileList.Items.Cast<VersionRow>().Select(r => r.FileName).SequenceEqual(plan.Lock.Files.Select(f => f.FileName)) ||
            string.IsNullOrEmpty(scan.LatestMinecraft) || !plan.Lock.Files.All(f => scan.Comparisons.ContainsKey(f.ProjectId)))
            throw new InvalidDataException("The displayed content does not match the catalog or installation plan.");
        if (!Next.IsEnabled || Next.Content.ToString() != "Download & install" ||
            plan.Lock.HasBeta && (BetaBox.Visibility != Visibility.Visible || string.IsNullOrEmpty(Betas.Text)))
            throw new InvalidDataException("The install action or reference plan is unavailable.");
        await Task.Run(() => Installer.Install(root, catalog, plan, true, null, default));
        var dir = Installer.GameDir(root, plan.Lock.Minecraft);
        var files = Directory.EnumerateFiles(Path.Combine(dir,"mods"),"*.jar")
            .Concat(Directory.EnumerateFiles(Path.Combine(dir,"resourcepacks"),"*.zip"))
            .Concat(Directory.EnumerateFiles(Path.Combine(dir,"shaderpacks"),"*.zip"))
            .ToDictionary(p => Path.GetFileName(p)!);
        if (files.Count != plan.Lock.Files.Length || plan.Lock.Files.Any(f =>
            !files.TryGetValue(f.FileName, out var path) || !Installer.Matches(path, f)))
            throw new InvalidDataException("Final installation check failed.");
        var inventory = System.Text.Json.JsonSerializer.Deserialize<PackageLock>(
            File.ReadAllBytes(Path.Combine(dir, "cozycraft.lock.json")), Catalog.Json)!;
        if (inventory.Files.Length != files.Count || inventory.Files.Any(f =>
            f.Sha512.Length != 128 || !Installer.Matches(files[f.FileName], f)))
            throw new InvalidDataException("Final inventory verification failed.");
        var options = File.ReadAllLines(Path.Combine(dir, "options.txt"));
        if (!options.Contains("fullscreen:true") || !options.Contains("exclusiveFullscreen:false") ||
            !options.Contains("onboardAccessibility:false"))
            throw new InvalidDataException("Missing borderless fullscreen or welcome screen settings.");
        var activePacks = System.Text.Json.JsonSerializer.Deserialize<string[]>(options.Single(
            s => s.StartsWith("resourcePacks:", StringComparison.Ordinal))["resourcePacks:".Length..])!;
        string Selected(string id) => "file/" + inventory.Files.Single(f => f.ProjectId == id).FileName;
        if (activePacks[^1] != Selected("ZyZknBVG") || activePacks.Distinct().Count() != activePacks.Length ||
            new[] { "uBBepXuH", "50dA9Sha", "405SacPR" }.Any(id => !activePacks.Contains(Selected(id))) ||
            !inventory.Files.Any(f => f.ProjectId == "3qAYkBMB"))
            throw new InvalidDataException("Resource pack selection or Polytone verification failed.");
        string sounds = Path.Combine(dir, "config", "presencefootsteps", "userconfig.json5");
        if (!File.Exists(sounds)) sounds = Path.ChangeExtension(sounds, ".json");
        using var audio = System.Text.Json.JsonDocument.Parse(File.ReadAllText(sounds), new()
        {
            AllowTrailingCommas = true, CommentHandling = System.Text.Json.JsonCommentHandling.Skip
        });
        if (audio.RootElement.GetProperty("volume").GetProperty("clientPlayerVolume").GetInt32() is < 0 or > 25)
            throw new InvalidDataException("Invalid footstep volume.");
    }
}
