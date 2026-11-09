using System.Windows;
using TasmoPanel.ViewModels;

namespace TasmoPanel.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        var vm = new MainViewModel();
        vm.ShowDeviceDialog = (config, rooms) => new DeviceDialog(config, rooms) { Owner = this }.ShowDialog() == true;
        DataContext = vm;
    }
}
