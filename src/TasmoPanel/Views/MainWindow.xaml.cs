using System.Windows;
using System.Windows.Controls;
using TasmoPanel.Localization;
using TasmoPanel.Services;
using TasmoPanel.ViewModels;

namespace TasmoPanel.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel(App.Settings);
        _vm.ShowDeviceDialog = (config, rooms) => new DeviceDialog(config, rooms) { Owner = TopWindow() }.ShowDialog() == true;
        _vm.ShowDetails = ShowDetails;
        _vm.ShowAddDevices = () => new AddDevicesWindow(_vm) { Owner = this }.ShowDialog();
        _vm.AskRoomName = (title, initial, validate) =>
        {
            var dialog = new RoomNameDialog(title, initial, validate) { Owner = this };
            return dialog.ShowDialog() == true ? dialog.RoomName : null;
        };
        _vm.Confirm = question => MessageBox.Show(TopWindow(), question, "TasmoPanel",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        DataContext = _vm;
    }

    /// <summary>The active modal window (e.g. Add devices) or this one, as owner of a dialog.</summary>
    private Window TopWindow() =>
        OwnedWindows.OfType<Window>().FirstOrDefault(w => w.IsActive) ?? this;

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

    /// <summary>"Move to room" on a card: a menu of all rooms plus "No room", the current one checked.</summary>
    private void MoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: DeviceViewModel device } button) return;
        var menu = new ContextMenu { PlacementTarget = button, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        menu.Items.Add(new MenuItem { Header = L.MoveToRoomTip, IsEnabled = false });
        foreach (var room in _vm.RoomNames.Append(""))
        {
            var item = new MenuItem
            {
                Header = room.Length == 0 ? L.RoomNone : room,
                IsChecked = RoomBook.Comparer.Equals(device.Room.Trim(), room),
            };
            item.Click += (_, _) => _vm.MoveToRoom(device, room);
            if (room.Length == 0 && _vm.RoomNames.Count > 0) menu.Items.Add(new Separator());
            menu.Items.Add(item);
        }
        if (_vm.RoomNames.Count == 0)
            menu.Items.Add(new MenuItem { Header = L.NoRoomsYet, IsEnabled = false });
        menu.Items.Add(new Separator());
        var add = new MenuItem { Header = L.AddRoomMenu };
        add.Click += (_, _) =>
        {
            if (_vm.AddRoom(select: false) is { } name) _vm.MoveToRoom(device, name);
        };
        menu.Items.Add(add);
        menu.IsOpen = true;
    }
}
