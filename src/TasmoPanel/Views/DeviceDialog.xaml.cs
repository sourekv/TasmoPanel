using System.Windows;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.Views;

public partial class DeviceDialog : Window
{
    private readonly DeviceConfig _config;

    public DeviceDialog(DeviceConfig config, IEnumerable<string> rooms)
    {
        InitializeComponent();
        _config = config;
        bool isNew = string.IsNullOrEmpty(config.Host);
        Heading.Text = isNew ? "Přidat zařízení" : "Upravit zařízení";

        KindBox.ItemsSource = Enum.GetValues<DeviceKind>();
        KindBox.SelectedItem = config.Kind;
        RoomBox.ItemsSource = rooms.ToList();
        RoomBox.Text = config.Room;
        NameBox.Text = config.Name;
        HostBox.Text = config.Host;
        PasswordBox.Password = config.Password ?? "";

        Loaded += (_, _) => (isNew ? HostBox : NameBox).Focus();
    }

    private async void Detect_Click(object sender, RoutedEventArgs e)
    {
        var host = HostBox.Text.Trim();
        if (host.Length == 0) return;
        Info.Text = "Zjišťuji…";
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var found = await Discovery.ProbeAsync(host, cts.Token);
            if (found == null)
            {
                Info.Text = "Na této adrese nebylo nalezeno zařízení Tasmota ani Shelly.";
                return;
            }
            KindBox.SelectedItem = found.Kind;
            if (string.IsNullOrWhiteSpace(NameBox.Text)) NameBox.Text = found.Name;
            Info.Text = $"Rozpoznáno: {found.Kind}, {found.Name}";
        }
        catch (Exception ex)
        {
            Info.Text = "Chyba: " + ex.Message;
        }
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var host = HostBox.Text.Trim();
        if (host.Length == 0)
        {
            Info.Text = "Zadej IP adresu zařízení.";
            HostBox.Focus();
            return;
        }
        _config.Host = host;
        _config.Name = string.IsNullOrWhiteSpace(NameBox.Text) ? host : NameBox.Text.Trim();
        _config.Kind = KindBox.SelectedItem is DeviceKind k ? k : DeviceKind.Tasmota;
        _config.Room = RoomBox.Text.Trim();
        _config.Password = string.IsNullOrEmpty(PasswordBox.Password) ? null : PasswordBox.Password;
        DialogResult = true;
    }
}
