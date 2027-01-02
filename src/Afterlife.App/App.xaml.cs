using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using Afterlife.Core;
using Afterlife.Infrastructure;

namespace Afterlife.App;

public partial class App : Application
{
    public static string LogDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AFTERLIFE", "logs");

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (AppEdition.Offline) Afterlife.Infrastructure.NexusHttp.Disable(); // no HTTP client is ever created
        // a refreshed login survives a restart; a login the user removed meanwhile stays removed
        else Afterlife.Infrastructure.NexusOAuth.Refreshed = c =>
        {
            var stored = Services.NexusKeyStore.Load() is { } s ? Afterlife.Infrastructure.NexusTokens.From(s) : null;
            if (stored is not null && stored.Login == Afterlife.Infrastructure.NexusTokens.From(c)?.Login) Services.NexusKeyStore.Save(c);
        };
        if (AppEdition.OAuthPreview && !Afterlife.Infrastructure.NexusOAuth.Available)
            Afterlife.Infrastructure.NexusOAuth.ClientId = AppEdition.PreviewClientId();
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) => { Log(args.Exception); args.SetObserved(); };

        // nxm:// links (Mod Manager Download) start AFTERLIFE with the link as argument.
        var link = e.Args.FirstOrDefault(a => a.StartsWith("nxm://", StringComparison.OrdinalIgnoreCase));
        _instance = new Services.SingleInstance();
        if (!_instance.IsFirst)
        {
            // another AFTERLIFE runs: hand the link over and never open a second window
            if (!Services.SingleInstance.Deliver(link ?? Afterlife.Infrastructure.LinkInbox.Activate, TimeSpan.FromSeconds(10)))
            {
                // A failed hand-off can display a warning but must never trigger the first-run picker.
                try { Languages.Select(AppSettings.Load().LanguageCode ?? "en"); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log(ex); }
                MessageBox.Show(I18n.Text("AFTERLIFE is already running, possibly as administrator, and did not take the link. ")
                    + I18n.Text("Close it, or start it without administrator rights, and try again."),
                    "AFTERLIFE", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            Shutdown();
            return;
        }

        // listen before the window is built: a link clicked while it starts must not find nobody there
        _instance.Listen(msg => Dispatcher.BeginInvoke(() => Deliver(msg)), ex => Log(ex));
        SelectLanguage();
        var window = new MainWindow(link);
        MainWindow = window;
        window.Show();
        foreach (var msg in _early) window.OnExternalMessage(msg);
        _early.Clear();
    }

    private void SelectLanguage()
    {
        try
        {
            if (AppSettings.StartupLanguage(AppSettings.SettingsFile, AppSettings.ResolveLibrary(null)) is { } saved)
            {
                Languages.Select(saved);
                return;
            }

            // WPF treats the first window as MainWindow. Closing this picker must not end the app.
            var mode = ShutdownMode;
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try
            {
                var picker = new Views.FirstLanguageWindow();
                Languages.Select(picker.ShowDialog() == true ? picker.Choice : "en");
            }
            finally { ShutdownMode = mode; }
            AppSettings.SaveLanguage(Languages.Current.Code);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(I18n.Text("Could not read or save your language preference. Check your settings folder."),
                "AFTERLIFE", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private Services.SingleInstance? _instance;
    private readonly List<string> _early = [];

    private void Deliver(string message)
    {
        if (MainWindow is MainWindow window) window.OnExternalMessage(message);
        else _early.Add(message);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
        // only now: a start while this one still counts as the running window would just hand over and exit
        if (_restart) StartAgain();
    }

    private bool _restart;

    /// <summary>Closes AFTERLIFE and starts it again. The caller has closed the library.</summary>
    public void Restart()
    {
        _restart = true;
        Shutdown();
    }

    private static void StartAgain()
    {
        try { using var next = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Log(ex);
            var code = AppSettings.Load().LanguageCode;
            var name = Languages.All.FirstOrDefault(l => l.Code == code)?.Name ?? Languages.Current.Name;
            MessageBox.Show(I18n.Format($"Restart AFTERLIFE to switch to {name}."), "AFTERLIFE", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var path = Log(e.Exception);
        MessageBox.Show(
            I18n.Text("Something went wrong in the window. Your game files are protected: unfinished changes are recovered on the next start.\n\n")
            + e.Exception.Message + (path is null ? "" : I18n.Format($"\n\nDetails: {path}")),
            "AFTERLIFE", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    private static string? Log(Exception? ex)
    {
        if (ex is null) return null;
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var path = Path.Combine(LogDirectory, $"error-{DateTime.Now:yyyyMMdd}.log");
            File.AppendAllText(path, $"[{DateTime.Now:O}] {Afterlife.Infrastructure.LogPrivacy.Scrub(ex.ToString())}\n\n");
            return path;
        }
        catch { return null; }
    }
}
