using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using TasmoPanel.Models;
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
        _vm.ShowDeviceDialog = (config, rooms, channels) => new DeviceDialog(config, rooms, channels) { Owner = TopWindow() }.ShowDialog() == true;
        _vm.ShowDetails = ShowDetails;
        _vm.ShowAddDevices = () => new AddDevicesWindow(_vm) { Owner = this }.ShowDialog();
        _vm.AskRoomName = (title, initial, validate) =>
        {
            var dialog = new RoomNameDialog(title, initial, validate) { Owner = this };
            return dialog.ShowDialog() == true ? dialog.RoomName : null;
        };
        _vm.Confirm = question => MessageBox.Show(TopWindow(), question, "TasmoPanel",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        // "No" is the default button, so that a stray Enter or Space does not switch the device off.
        _vm.ConfirmOff = question => MessageBox.Show(TopWindow(), question, "TasmoPanel",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        _vm.ShowInfo = message => MessageBox.Show(TopWindow(), message, "TasmoPanel", MessageBoxButton.OK, MessageBoxImage.Information);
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

    /// <summary>
    /// Right click on a power button: icon menu. A single-channel device changes its icon; a channel of a
    /// multi-channel device gets its own icon or "Same as device", the device icon is in a submenu.
    /// </summary>
    private void PowerButton_RightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Button { DataContext: ChannelViewModel channel } button) return;
        e.Handled = true;
        var device = channel.Device;
        bool multi = device.Channels.Count > 1;
        var menu = new ContextMenu { PlacementTarget = button };
        menu.Items.Add(new MenuItem
        {
            Header = multi ? $"{L.IconMenu} · {L.IconForChannel(channel.Index + 1)}" : L.IconMenu,
            IsEnabled = false,
        });

        if (multi)
        {
            bool own = device.Config.ChannelIcons?.ContainsKey(channel.Index) == true;
            var same = new MenuItem { Header = L.IconSameAsDevice, IsChecked = !own, Icon = IconImage(device.Config.Icon) };
            same.Click += (_, _) => _vm.SetChannelIcon(channel, null);
            menu.Items.Add(same);
            menu.Items.Add(new Separator());
        }
        foreach (var icon in DeviceIcons.All)
        {
            bool isChosen = multi
                ? device.Config.ChannelIcons?.TryGetValue(channel.Index, out var o) == true && o == icon
                : device.Config.Icon == icon;
            var item = new MenuItem { Header = L.Icon(icon), IsChecked = isChosen, Icon = IconImage(icon) };
            item.Click += (_, _) => _vm.SetChannelIcon(channel, icon);
            menu.Items.Add(item);
        }

        if (multi)
        {
            menu.Items.Add(new Separator());
            var whole = new MenuItem { Header = L.IconWholeDevice };
            foreach (var icon in DeviceIcons.All)
            {
                var item = new MenuItem { Header = L.Icon(icon), IsChecked = device.Config.Icon == icon, Icon = IconImage(icon) };
                item.Click += (_, _) => _vm.SetDeviceIcon(device, icon);
                whole.Items.Add(item);
            }
            menu.Items.Add(whole);
        }
        menu.IsOpen = true;
    }

    private static Path IconImage(DeviceIcon icon)
    {
        var path = new Path
        {
            Data = DeviceIcons.Geometry(icon),
            Width = 20,
            Height = 20,
            Stretch = Stretch.None,
            StrokeThickness = 1.6,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            RenderTransform = new ScaleTransform(0.8, 0.8, 10, 10),
        };
        path.SetResourceReference(Shape.StrokeProperty, "TextBrush");
        return path;
    }

    // ------------------------------------------------------------ reordering cards by dragging

    private const string CardFormat = "TasmoPanel.Card";
    private Point _dragStart;
    private FrameworkElement? _pressedCard;

    /// <summary>Remembers where a drag may start; not on buttons, sliders and other controls of the card.</summary>
    private void Card_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        _pressedCard = IsOnControl(e.OriginalSource as DependencyObject, (DependencyObject)sender) ? null : (FrameworkElement)sender;
        _dragStart = e.GetPosition(this);
    }

    private void Card_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_pressedCard != sender || e.LeftButton != MouseButtonState.Pressed) return;
        var delta = e.GetPosition(this) - _dragStart;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        var card = _pressedCard;
        _pressedCard = null;
        if (card.DataContext is not DeviceViewModel device) return;
        card.Opacity = 0.45;
        try { DragDrop.DoDragDrop(card, new DataObject(CardFormat, device), DragDropEffects.Move); }
        finally { card.Opacity = 1; }
    }

    private FrameworkElement? _markedCard;

    /// <summary>Card roots (template grids) of the visible cards in display order, with their items.</summary>
    private List<(FrameworkElement Root, DeviceViewModel Device)> VisibleCards()
    {
        var cards = new List<(FrameworkElement, DeviceViewModel)>();
        foreach (var item in CardList.Items)
        {
            if (item is not DeviceViewModel device) continue;
            if (CardList.ItemContainerGenerator.ContainerFromItem(item) is not ContentPresenter { IsVisible: true } presenter) continue;
            if (VisualTreeHelper.GetChildrenCount(presenter) > 0 && VisualTreeHelper.GetChild(presenter, 0) is FrameworkElement root)
                cards.Add((root, device));
        }
        return cards;
    }

    /// <summary>Card to drop next to, the side and whether the cards get stacked, plus where to show the marker; null when nothing would change.</summary>
    private (DeviceViewModel Device, bool After, bool Stack, FrameworkElement Mark, DeviceOrder.DropSide Side)? FindDrop(DragEventArgs e)
    {
        if (e.Data.GetData(CardFormat) is not DeviceViewModel dragged) return null;
        var cards = VisibleCards();
        if (cards.Count == 0) return null;
        var bounds = cards.Select(c => c.Root.TransformToAncestor(CardScroll)
            .TransformBounds(new Rect(0, 0, c.Root.ActualWidth, c.Root.ActualHeight))).ToList();
        // A card with its right margin; two of them must fit for cards to stand side by side.
        double slot = cards[0].Root.ActualWidth + cards[0].Root.Margin.Right;
        bool singleColumn = CardList.ActualWidth < 2 * slot;
        if (DeviceOrder.DropTarget(bounds, e.GetPosition(CardScroll), singleColumn) is not { } drop) return null;
        var device = cards[drop.Index].Device;
        if (!DeviceOrder.Changes(_vm.Devices, dragged, device, drop.After, drop.Stack, d => d.NewRow)) return null;
        return (device, drop.After, drop.Stack, cards[drop.MarkIndex].Root, drop.MarkSide);
    }

    private void CardScroll_DragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var drop = FindDrop(e);
        e.Effects = drop == null ? DragDropEffects.None : DragDropEffects.Move;
        ShowDropMark(drop?.Mark, drop?.Side ?? DeviceOrder.DropSide.Left);
    }

    private void CardScroll_DragLeave(object sender, DragEventArgs e)
    {
        var p = e.GetPosition(CardScroll);
        if (p.X < 0 || p.Y < 0 || p.X >= CardScroll.ActualWidth || p.Y >= CardScroll.ActualHeight) ShowDropMark(null, DeviceOrder.DropSide.Left);
    }

    private void CardScroll_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        var drop = FindDrop(e);
        ShowDropMark(null, DeviceOrder.DropSide.Left);
        if (drop is { } d && e.Data.GetData(CardFormat) is DeviceViewModel dragged)
            _vm.MoveCard(dragged, d.Device, d.After, d.Stack);
    }

    /// <summary>Scrolls the card list while a card is dragged near its top or bottom edge.</summary>
    private void CardScroll_PreviewDragOver(object sender, DragEventArgs e)
    {
        const double edge = 40, step = 18;
        double y = e.GetPosition(CardScroll).Y;
        if (y < edge) CardScroll.ScrollToVerticalOffset(CardScroll.VerticalOffset - step);
        else if (y > CardScroll.ActualHeight - edge) CardScroll.ScrollToVerticalOffset(CardScroll.VerticalOffset + step);
    }

    /// <summary>Shows one bar on the given side of <paramref name="card"/>; null hides it.</summary>
    private void ShowDropMark(FrameworkElement? card, DeviceOrder.DropSide side)
    {
        if (_markedCard != null && _markedCard != card) SetMarks(_markedCard, null);
        _markedCard = card;
        if (card != null)
            SetMarks(card, side switch
            {
                DeviceOrder.DropSide.Top => "DropAbove",
                DeviceOrder.DropSide.Bottom => "DropBelow",
                DeviceOrder.DropSide.Right => "DropAfter",
                _ => "DropBefore",
            });
    }

    private static void SetMarks(FrameworkElement card, string? visible)
    {
        foreach (var name in new[] { "DropBefore", "DropAfter", "DropAbove", "DropBelow" })
            if (card.FindName(name) is UIElement mark) mark.Visibility = name == visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private static bool IsOnControl(DependencyObject? element, DependencyObject card)
    {
        for (var e = element; e != null && e != card; e = e is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(e) : LogicalTreeHelper.GetParent(e))
            if (e is System.Windows.Controls.Primitives.ButtonBase or Slider or TextBox or System.Windows.Controls.Primitives.ScrollBar) return true;
        return false;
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
