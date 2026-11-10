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
        DataContext = vm;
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
