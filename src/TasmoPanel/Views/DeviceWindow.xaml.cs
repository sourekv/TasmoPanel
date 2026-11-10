using System.ComponentModel;
using System.Windows;
using TasmoPanel.Localization;
using TasmoPanel.ViewModels;

namespace TasmoPanel.Views;

/// <summary>Detail window of one device (energy, timers, device settings, information).</summary>
public partial class DeviceWindow : Window
{
    private readonly DeviceDetailViewModel _vm;

    public DeviceWindow(DeviceViewModel device)
    {
        InitializeComponent();
        _vm = new DeviceDetailViewModel(device)
        {
            Confirm = text => MessageBox.Show(this, text, "TasmoPanel", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes,
            EditTimerDialog = (timer, outputs) =>
            {
                var dialog = new TimerDialog(new TimerEditViewModel(timer, outputs)) { Owner = this };
                return dialog.ShowDialog() == true ? dialog.Result : null;
            },
        };
        DataContext = _vm;
        UpdateTitle();
        device.PropertyChanged += Device_PropertyChanged;
        L.LanguageChanged += UpdateTitle;
        Closed += (_, _) =>
        {
            device.PropertyChanged -= Device_PropertyChanged;
            L.LanguageChanged -= UpdateTitle;
            _vm.Dispose();
        };
    }

    private void Device_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DeviceViewModel.Name)) UpdateTitle();
    }

    private void UpdateTitle() => Title = $"{_vm.Device.Name} – {L.Get("DetailsTitle")}";
}
