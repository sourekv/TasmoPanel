using System.Windows;
using TasmoPanel.Localization;
using TasmoPanel.ViewModels;

namespace TasmoPanel.Views;

/// <summary>Finding devices on the network and adding them manually (service functions kept off the main panel).</summary>
public partial class AddDevicesWindow : Window
{
    public AddDevicesWindow(MainViewModel main)
    {
        InitializeComponent();
        var vm = new AddDevicesViewModel(main)
        {
            ShowError = message => MessageBox.Show(this, message, L.ErrorCaption, MessageBoxButton.OK, MessageBoxImage.Warning),
        };
        DataContext = vm;
        Closed += (_, _) => vm.Cancel();
    }
}
