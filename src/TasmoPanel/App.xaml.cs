using System.Windows;

namespace TasmoPanel;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show(args.Exception.Message, "TasmoPanel – chyba", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        Services.ThemeManager.Start();
        base.OnStartup(e);
    }
}
