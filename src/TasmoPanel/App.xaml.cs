using System.Windows;
using TasmoPanel.Localization;
using TasmoPanel.Services;

namespace TasmoPanel;

public partial class App : Application
{
    public static AppSettings Settings { get; private set; } = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, L.ErrorCaption, MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        Settings = AppSettings.Load();
        // TASMOPANEL_LANG=cs|en overrides the start language for testing (not saved).
        L.Current = L.Resolve(Environment.GetEnvironmentVariable("TASMOPANEL_LANG") is { Length: > 0 } forced && L.IsSupported(forced)
            ? forced
            : Settings.Language);
        ThemeManager.Start(Settings.Theme);
        base.OnStartup(e);
    }
}
