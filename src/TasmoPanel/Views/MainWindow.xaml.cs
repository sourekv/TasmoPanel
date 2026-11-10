using System.Windows;
using TasmoPanel.ViewModels;

namespace TasmoPanel.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainViewModel(App.Settings);
        vm.ShowDeviceDialog = (config, rooms) => new DeviceDialog(config, rooms) { Owner = this }.ShowDialog() == true;
        vm.ShowDetails = ShowDetails;
        DataContext = vm;
    }

    /// <summary>One detail window per device; a second click brings the open one to the front.</summary>
    private readonly Dictionary<string, DeviceWindow> _details = new();

    private void ShowDetails(DeviceViewModel device)
    {
        if (_details.TryGetValue(device.Config.Id, out var open))
        {
            if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }
        var window = new DeviceWindow(device) { Owner = this };
        window.Closed += (_, _) => _details.Remove(device.Config.Id);
        _details[device.Config.Id] = window;
        window.Show();
    }

    /// <summary>Opens the settings menu below the gear button on a normal (left) click.</summary>
    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = SettingsButton.ContextMenu!;
        menu.DataContext = DataContext; // a ContextMenu is outside the window's tree
        menu.PlacementTarget = SettingsButton;
        menu.IsOpen = true;
    }
}
