using System.Windows;
using TasmoPanel.Localization;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.Views;

public partial class DeviceDialog : Window
{
    private readonly DeviceConfig _config;
    private readonly List<IconOption> _deviceIcons = DeviceIcons.All.Select(i => new IconOption(i, L.Icon(i))).ToList();
    private readonly List<ChannelIconRow> _channelIcons;

    /// <param name="channels">Relay channels the device reported (0 when not known yet).</param>
    public DeviceDialog(DeviceConfig config, IEnumerable<string> rooms, int channels = 0)
    {
        InitializeComponent();
        _config = config;
        bool isNew = string.IsNullOrEmpty(config.Host);
        Heading.Text = isNew ? L.DialogAddTitle : L.DialogEditTitle;
        Title = Heading.Text;

        KindBox.ItemsSource = Enum.GetValues<DeviceKind>();
        KindBox.SelectedItem = config.Kind;
        RoomBox.ItemsSource = rooms.ToList();
        RoomBox.Text = config.Room;
        NameBox.Text = config.Name;
        HostBox.Text = config.Host;
        PasswordBox.Password = config.Password ?? "";
        ConfirmOffBox.IsChecked = config.ConfirmOff;

        IconBox.ItemsSource = _deviceIcons;
        IconBox.SelectedItem = _deviceIcons.First(o => o.Value == config.Icon);
        var channelOptions = new[] { new IconOption(null, L.IconSameAsDevice) }.Concat(_deviceIcons).ToList();
        _channelIcons = Enumerable.Range(0, channels > 1 ? channels : 0)
            .Select(i =>
            {
                DeviceIcon? own = config.ChannelIcons != null && config.ChannelIcons.TryGetValue(i, out var icon) ? icon : null;
                return new ChannelIconRow(i, L.IconForChannel(i + 1), channelOptions, channelOptions.First(o => o.Value == own));
            })
            .ToList();
        ChannelIconsList.ItemsSource = _channelIcons;
        ChannelIconsPanel.Visibility = _channelIcons.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        Loaded += (_, _) => (isNew ? HostBox : NameBox).Focus();
    }

    private async void Detect_Click(object sender, RoutedEventArgs e)
    {
        var host = HostBox.Text.Trim();
        if (host.Length == 0) return;
        Info.Text = L.Detecting;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var found = await Discovery.ProbeAsync(host, cts.Token);
            if (found == null)
            {
                Info.Text = L.DetectNotFound;
                return;
            }
            KindBox.SelectedItem = found.Kind;
            if (string.IsNullOrWhiteSpace(NameBox.Text)) NameBox.Text = found.Name;
            Info.Text = L.DetectFound(found.Kind.ToString(), found.Name);
        }
        catch (Exception ex)
        {
            Info.Text = L.DescribeError(ex);
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var host = HostBox.Text.Trim();
        if (host.Length == 0)
        {
            Info.Text = L.ErrHostRequired;
            HostBox.Focus();
            return;
        }
        _config.Host = host;
        _config.Name = string.IsNullOrWhiteSpace(NameBox.Text) ? host : NameBox.Text.Trim();
        _config.Kind = KindBox.SelectedItem is DeviceKind k ? k : DeviceKind.Tasmota;
        _config.Room = RoomBox.Text.Trim();
        _config.Password = string.IsNullOrEmpty(PasswordBox.Password) ? null : PasswordBox.Password;
        _config.ConfirmOff = ConfirmOffBox.IsChecked == true;
        _config.SetDeviceIcon(IconBox.SelectedItem is IconOption { Value: { } icon } ? icon : DeviceIcon.Power);
        foreach (var row in _channelIcons) _config.SetChannelIcon(row.Index, row.Selected.Value);
        DialogResult = true;
    }
}

/// <summary>One item of an icon combo box; Value null means "same as device".</summary>
public sealed record IconOption(DeviceIcon? Value, string Name);

/// <summary>Icon choice of one relay channel in the device dialog.</summary>
public sealed class ChannelIconRow
{
    public ChannelIconRow(int index, string label, IReadOnlyList<IconOption> options, IconOption selected)
    {
        Index = index;
        Label = label;
        Options = options;
        Selected = selected;
    }

    public int Index { get; }
    public string Label { get; }
    public IReadOnlyList<IconOption> Options { get; }
    public IconOption Selected { get; set; }
}
