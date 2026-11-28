using System;
using System.IO;
using System.Windows;

namespace KlinWin;

public partial class App : System.Windows.Application
{
    public const string AppVersion = "1.1.0";

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            LogError("DispatcherUnhandledException", args.Exception);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                LogError("UnhandledException", ex);
            }
        };

        try
        {
            var window = new MainWindow();
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            LogError("OnStartup", ex);
            System.Windows.MessageBox.Show(
                $"Erro ao iniciar o KlinWin:\n{ex.Message}",
                "KlinWin",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    public static void LogError(string context, Exception ex)
    {
        try
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "KlinWin");
            Directory.CreateDirectory(dir);
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\n";
            File.AppendAllText(Path.Combine(dir, "klinwin.log"), line);
        }
        catch
        {
        }
    }
}
