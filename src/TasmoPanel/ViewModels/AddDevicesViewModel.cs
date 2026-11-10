using System.Collections.ObjectModel;
using System.Net;
using System.Windows.Input;
using TasmoPanel.Localization;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.ViewModels;

/// <summary>A device found by the scan. Devices already in the list are shown but cannot be selected.</summary>
public class FoundDevice : ObservableObject
{
    private readonly Action _selectionChanged;
    private bool _isSelected;
    private bool _isKnown;

    public FoundDevice(DeviceConfig config, bool isKnown, Action selectionChanged)
    {
        Config = config;
        _isKnown = isKnown;
        _isSelected = !isKnown;
        _selectionChanged = selectionChanged;
    }

    public DeviceConfig Config { get; }
    public string Name => Config.Name;
    public string Subtitle => $"{Config.Host} · {DeviceViewModel.KindName(Config.Kind)}";

    public bool IsKnown
    {
        get => _isKnown;
        set
        {
            if (!Set(ref _isKnown, value)) return;
            OnPropertyChanged(nameof(CanSelect));
            if (value) IsSelected = false;
        }
    }
    public bool CanSelect => !IsKnown;

    public bool IsSelected
    {
        get => _isSelected;
        set { if (Set(ref _isSelected, value)) _selectionChanged(); }
    }
}

/// <summary>The Add devices window: scan an IP range, pick found devices and a room, or add one manually.</summary>
public class AddDevicesViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private string _scanRange;
    private bool _isScanning;
    private string _status = "";
    private RoomItem _room;
    private CancellationTokenSource? _scanCts;

    public AddDevicesViewModel(MainViewModel main)
    {
        _main = main;
        _scanRange = main.ScanRange;
        RoomOptions.Add(new RoomItem(RoomKind.None));
        foreach (var r in main.RoomNames) RoomOptions.Add(new RoomItem(RoomKind.Named, r));
        _room = RoomOptions.FirstOrDefault(r => r.IsNamed && RoomBook.Comparer.Equals(r.Name, main.DefaultRoom)) ?? RoomOptions[0];

        ScanCommand = new RelayCommand(_ => ToggleScanAsync());
        AddSelectedCommand = new RelayCommand(_ => AddSelected(), _ => SelectedCount > 0);
        AddManuallyCommand = new RelayCommand(_ => AddManually());
    }

    /// <summary>Error box. Set by the view.</summary>
    public Action<string>? ShowError { get; set; }

    public string ScanRange { get => _scanRange; set => Set(ref _scanRange, value); }

    public bool IsScanning
    {
        get => _isScanning;
        private set { if (Set(ref _isScanning, value)) OnPropertyChanged(nameof(ScanButtonText)); }
    }
    public string ScanButtonText => IsScanning ? L.ScanStop : L.Scan;

    /// <summary>Scan progress or result.</summary>
    public string Status { get => _status; private set => Set(ref _status, value); }

    public ObservableCollection<FoundDevice> Found { get; } = new();
    public bool HasFound => Found.Count > 0;

    public ObservableCollection<RoomItem> RoomOptions { get; } = new();
    public RoomItem Room { get => _room; set { if (value != null) Set(ref _room, value); } }
    private string RoomName => Room.IsNamed ? Room.Name : "";

    public int SelectedCount => Found.Count(f => f.IsSelected);
    public string AddSelectedText => L.AddSelected(SelectedCount);

    public ICommand ScanCommand { get; }
    public ICommand AddSelectedCommand { get; }
    public ICommand AddManuallyCommand { get; }

    private void SelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(AddSelectedText));
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Stops a running scan (window closed).</summary>
    public void Cancel() => _scanCts?.Cancel();

    private async Task ToggleScanAsync()
    {
        if (IsScanning)
        {
            _scanCts?.Cancel();
            return;
        }

        List<IPAddress> hosts;
        try { hosts = Discovery.ParseRanges(ScanRange); }
        catch (RangeFormatException ex)
        {
            ShowError?.Invoke(ex.PrefixOutOfRange ? L.RangePrefix(ex.Item) : L.RangeInvalid(ex.Item));
            return;
        }
        if (hosts.Count == 0) { ShowError?.Invoke(L.RangeEmpty); return; }
        _main.ScanRange = ScanRange.Trim();

        IsScanning = true;
        Found.Clear();
        OnPropertyChanged(nameof(HasFound));
        SelectionChanged();
        _scanCts = new CancellationTokenSource();
        var progress = new Progress<(int done, int total)>(p => { if (IsScanning) Status = L.StatusScanning(p.done, p.total); });
        try
        {
            var found = await Discovery.ScanAsync(hosts, progress, _scanCts.Token);
            foreach (var cfg in found) Found.Add(new FoundDevice(cfg, _main.IsKnownHost(cfg.Host), SelectionChanged));
            int fresh = Found.Count(f => !f.IsKnown);
            Status = found.Count == 0 ? L.ScanNothing : L.ScanFound(found.Count, fresh);
        }
        catch (OperationCanceledException)
        {
            Status = L.StatusScanStopped;
        }
        finally
        {
            IsScanning = false;
            _scanCts.Dispose();
            _scanCts = null;
            OnPropertyChanged(nameof(HasFound));
            SelectionChanged();
        }
    }

    private void AddSelected()
    {
        var selected = Found.Where(f => f.IsSelected).ToList();
        int added = _main.AddDevices(selected.Select(f => f.Config), RoomName);
        foreach (var f in selected) f.IsKnown = true;
        Status = L.AddedCount(added);
    }

    private void AddManually()
    {
        var cfg = _main.AddDeviceManually(RoomName);
        if (cfg == null) return;
        foreach (var f in Found.Where(f => string.Equals(f.Config.Host, cfg.Host, StringComparison.OrdinalIgnoreCase))) f.IsKnown = true;
        Status = L.AddedCount(1);
    }
}
