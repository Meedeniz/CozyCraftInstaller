using System.IO;
using System.Windows;
using CozyCraft.Core;

namespace CozyCraft.Setup;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--verify-bundle"] or ["--test-install-with-betas"])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int exit = 1;
            try
            {
                Bundle.VerifyStartup();
                if (e.Args[0] == "--test-install-with-betas")
                {
                    var root = Directory.CreateTempSubdirectory("CozyCraft-EXE-");
                    try
                    {
                        File.WriteAllText(Path.Combine(root.FullName, "launcher_profiles.json"), "{\"profiles\":{}}");
                        var window = new MainWindow(root.FullName);
                        await window.VerifyInstallation();
                    }
                    finally { root.Delete(true); }
                }
                exit = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex.Message); }
            Shutdown(exit);
            return;
        }
        try
        {
            Bundle.VerifyStartup();
            new MainWindow().Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "CozyCraft Setup", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
}
