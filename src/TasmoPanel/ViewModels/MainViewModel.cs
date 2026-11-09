using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.ViewModels;

public class MainViewModel : ObservableObject
{
    public const string AllRooms = "Všechna zařízení";
    public const string NoRoom = "Bez místnosti";

    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(5) };
    private string _selectedRoom = AllRooms;
    private string _scanRange;
    private string _status = "";
    private bool _isScanning;
    private CancellationTokenSource? _scanCts;

    public MainViewModel()
    {
        foreach (var cfg in DeviceStore.Load()) Devices.Add(new DeviceViewModel(cfg));

        View = CollectionViewSource.GetDefaultView(Devices);
        View.Filter = o => o is DeviceViewModel d && MatchesRoom(d);
        View.SortDescriptions.Add(new SortDescription(nameof(DeviceViewModel.Name), ListSortDirection.Ascending));

        _scanRange = string.Join(", ", Discovery.LocalRanges());
        RebuildRooms();

        ScanCommand = new RelayCommand(_ => ToggleScanAsync());
        AddCommand = new RelayCommand(_ => AddDevice());
        EditCommand = new RelayCommand(p => EditDevice(p as DeviceViewModel));
        RemoveCommand = new RelayCommand(p => RemoveDevice(p as DeviceViewModel));
        RefreshCommand = new RelayCommand(_ => RefreshAllAsync());
        RoomOnCommand = new RelayCommand(_ => SetRoomAsync(true));
        RoomOffCommand = new RelayCommand(_ => SetRoomAsync(false));

        _poll.Tick += async (_, _) => await RefreshAllAsync();
        _poll.Start();
        _ = RefreshAllAsync();
        UpdateStatus();
    }

    /// <summary>Opens the add/edit dialog. Set by the view; returns true when the user confirmed.</summary>
    public Func<DeviceConfig, IEnumerable<string>, bool>? ShowDeviceDialog { get; set; }

    public ObservableCollection<DeviceViewModel> Devices { get; } = new();
    public ICollectionView View { get; }
    public ObservableCollection<string> Rooms { get; } = new();

    public string SelectedRoom
    {
        get => _selectedRoom;
        set
        {
            if (!Set(ref _selectedRoom, value ?? AllRooms)) return;
            View.Refresh();
            OnPropertyChanged(nameof(RoomTitle));
        }
    }

    public string RoomTitle => SelectedRoom;
    public string ScanRange { get => _scanRange; set => Set(ref _scanRange, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool IsScanning
    {
        get => _isScanning;
        private set { if (Set(ref _isScanning, value)) OnPropertyChanged(nameof(ScanButtonText)); }
    }
    public string ScanButtonText => IsScanning ? "Zastavit" : "Hledat zařízení";
    public bool IsEmpty => Devices.Count == 0;

    public ICommand ScanCommand { get; }
    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand RoomOnCommand { get; }
    public ICommand RoomOffCommand { get; }

    private bool MatchesRoom(DeviceViewModel d) => SelectedRoom switch
    {
        AllRooms => true,
        NoRoom => string.IsNullOrWhiteSpace(d.Room),
        _ => string.Equals(d.Room, SelectedRoom, StringComparison.CurrentCultureIgnoreCase),
    };

    private IEnumerable<string> NamedRooms() => Devices.Select(d => d.Room.Trim())
        .Where(r => r.Length > 0)
        .Distinct(StringComparer.CurrentCultureIgnoreCase)
        .OrderBy(r => r, StringComparer.CurrentCulture);

    private void RebuildRooms()
    {
        var selected = SelectedRoom;
        Rooms.Clear();
        Rooms.Add(AllRooms);
        foreach (var r in NamedRooms()) Rooms.Add(r);
        if (Devices.Any(d => string.IsNullOrWhiteSpace(d.Room)) && Rooms.Count > 1) Rooms.Add(NoRoom);
        SelectedRoom = Rooms.Contains(selected) ? selected : AllRooms;
        OnPropertyChanged(nameof(SelectedRoom));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void Save()
    {
        try { DeviceStore.Save(Devices.Select(d => d.Config)); }
        catch (Exception ex) { MessageBox.Show($"Nepodařilo se uložit seznam zařízení:\n{ex.Message}", "TasmoPanel"); }
    }

    private void UpdateStatus()
    {
        if (IsScanning) return;
        var online = Devices.Count(d => d.IsOnline);
        Status = Devices.Count == 0 ? "Žádná zařízení" : $"{Devices.Count} zařízení, {online} online";
    }

    private async Task RefreshAllAsync()
    {
        await Task.WhenAll(Devices.ToList().Select(d => d.RefreshAsync()));
        UpdateStatus();
    }

    private async Task SetRoomAsync(bool on)
    {
        var targets = Devices.Where(MatchesRoom).ToList();
        await Task.WhenAll(targets.Select(d => d.SetAllAsync(on)));
    }

    private void AddDevice()
    {
        var cfg = new DeviceConfig { Room = SelectedRoom is AllRooms or NoRoom ? "" : SelectedRoom };
        if (ShowDeviceDialog?.Invoke(cfg, NamedRooms()) != true) return;
        var vm = new DeviceViewModel(cfg);
        Devices.Add(vm);
        RebuildRooms();
        Save();
        _ = vm.RefreshAsync();
    }

    private void EditDevice(DeviceViewModel? vm)
    {
        if (vm == null) return;
        if (ShowDeviceDialog?.Invoke(vm.Config, NamedRooms()) != true) return;
        vm.ConfigChanged();
        RebuildRooms();
        View.Refresh();
        Save();
    }

    private void RemoveDevice(DeviceViewModel? vm)
    {
        if (vm == null) return;
        if (MessageBox.Show($"Odebrat zařízení „{vm.Name}“ ze seznamu?", "TasmoPanel",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        Devices.Remove(vm);
        RebuildRooms();
        Save();
        UpdateStatus();
    }

    private async Task ToggleScanAsync()
    {
        if (IsScanning)
        {
            _scanCts?.Cancel();
            return;
        }

        List<System.Net.IPAddress> hosts;
        try { hosts = Discovery.ParseRanges(ScanRange); }
        catch (FormatException ex) { MessageBox.Show(ex.Message, "TasmoPanel"); return; }
        if (hosts.Count == 0) { MessageBox.Show("Zadej rozsah adres, např. 192.168.1.0/24", "TasmoPanel"); return; }

        IsScanning = true;
        _scanCts = new CancellationTokenSource();
        var progress = new Progress<(int done, int total)>(p => Status = $"Hledám… {p.done}/{p.total}");
        int added = 0, foundCount = 0;
        try
        {
            var found = await Discovery.ScanAsync(hosts, progress, _scanCts.Token);
            foundCount = found.Count;
            foreach (var cfg in found)
            {
                if (Devices.Any(d => d.Config.Host == cfg.Host)) continue;
                cfg.Room = SelectedRoom is AllRooms or NoRoom ? "" : SelectedRoom;
                var vm = new DeviceViewModel(cfg);
                Devices.Add(vm);
                _ = vm.RefreshAsync();
                added++;
            }
            if (added > 0) { RebuildRooms(); Save(); }
            IsScanning = false;
            Status = $"Nalezeno {foundCount} zařízení, přidáno {added} nových";
        }
        catch (OperationCanceledException)
        {
            IsScanning = false;
            Status = "Hledání zastaveno";
        }
        finally
        {
            IsScanning = false;
            _scanCts.Dispose();
            _scanCts = null;
        }
    }
}
