using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using TasmoPanel.Localization;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.ViewModels;

public enum RoomKind { All, Named, None }

/// <summary>Entry of the room list. The two special entries are translated; named rooms are shown as typed.</summary>
public class RoomItem : ObservableObject
{
    public RoomItem(RoomKind kind, string name = "")
    {
        Kind = kind;
        Name = name;
    }

    public RoomKind Kind { get; }
    public string Name { get; }

    public string Display => Kind switch
    {
        RoomKind.All => L.RoomAll,
        RoomKind.None => L.RoomNone,
        _ => Name,
    };

    public bool SameAs(RoomItem? other) => other != null && other.Kind == Kind &&
        string.Equals(other.Name, Name, StringComparison.CurrentCultureIgnoreCase);

    public void LanguageChanged() => OnPropertyChanged(nameof(Display));
}

/// <summary>Checkable item of a settings submenu (Language, Theme). Code null = same as Windows.</summary>
public class MenuOption : ObservableObject
{
    private readonly Func<string> _display;
    private bool _isSelected;

    public MenuOption(string? code, Func<string> display, Action<MenuOption> select)
    {
        Code = code;
        _display = display;
        SelectCommand = new RelayCommand(_ => select(this));
    }

    public string? Code { get; }
    public string Display => _display();
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    /// <summary>Own command, because menu items in a popup cannot reach the window's DataContext.</summary>
    public ICommand SelectCommand { get; }

    public void LanguageChanged() => OnPropertyChanged(nameof(Display));
}

public class MainViewModel : ObservableObject
{
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly AppSettings _settings;
    private RoomItem _selectedRoom = new(RoomKind.All);
    private string _scanRange;
    private Func<string> _status = () => "";
    private bool _isScanning;
    private CancellationTokenSource? _scanCts;

    public MainViewModel(AppSettings settings)
    {
        _settings = settings;
        foreach (var cfg in DeviceStore.Load()) Devices.Add(new DeviceViewModel(cfg));

        View = CollectionViewSource.GetDefaultView(Devices);
        View.Filter = o => o is DeviceViewModel d && MatchesRoom(d);
        View.SortDescriptions.Add(new SortDescription(nameof(DeviceViewModel.Name), ListSortDirection.Ascending));

        _scanRange = string.Join(", ", Discovery.LocalRanges());
        RebuildRooms();

        // Language names are always shown in their own language; only "Same as Windows" is translated.
        LanguageOptions.Add(new MenuOption(null, () => L.SameAsWindows, SetLanguage));
        foreach (var lang in L.Languages) LanguageOptions.Add(new MenuOption(lang.Code, () => lang.Name, SetLanguage));
        ThemeOptions.Add(new MenuOption(null, () => L.SameAsWindows, SetTheme));
        ThemeOptions.Add(new MenuOption(ThemeManager.LightCode, () => L.ThemeLight, SetTheme));
        ThemeOptions.Add(new MenuOption(ThemeManager.DarkCode, () => L.ThemeDark, SetTheme));
        MarkSelected();

        ScanCommand = new RelayCommand(_ => ToggleScanAsync());
        AddCommand = new RelayCommand(_ => AddDevice());
        EditCommand = new RelayCommand(p => EditDevice(p as DeviceViewModel));
        RemoveCommand = new RelayCommand(p => RemoveDevice(p as DeviceViewModel));
        DetailsCommand = new RelayCommand(p => { if (p is DeviceViewModel d) ShowDetails?.Invoke(d); });
        RefreshCommand = new RelayCommand(_ => RefreshAllAsync());
        RoomOnCommand = new RelayCommand(_ => SetRoomAsync(true));
        RoomOffCommand = new RelayCommand(_ => SetRoomAsync(false));

        L.LanguageChanged += OnLanguageChanged;

        _poll.Tick += async (_, _) => await RefreshAllAsync();
        _poll.Start();
        _ = RefreshAllAsync();
        UpdateStatus();
    }

    /// <summary>Opens the add/edit dialog. Set by the view; returns true when the user confirmed.</summary>
    public Func<DeviceConfig, IEnumerable<string>, bool>? ShowDeviceDialog { get; set; }

    /// <summary>Opens the detail window of a device. Set by the view.</summary>
    public Action<DeviceViewModel>? ShowDetails { get; set; }

    public ObservableCollection<DeviceViewModel> Devices { get; } = new();
    public ICollectionView View { get; }
    public ObservableCollection<RoomItem> Rooms { get; } = new();
    public ObservableCollection<MenuOption> LanguageOptions { get; } = new();
    public ObservableCollection<MenuOption> ThemeOptions { get; } = new();

    public RoomItem SelectedRoom
    {
        get => _selectedRoom;
        set
        {
            // The ListBox briefly sets null while the room list is rebuilt.
            if (value == null || !Set(ref _selectedRoom, value)) return;
            View.Refresh();
            OnPropertyChanged(nameof(RoomTitle));
        }
    }

    public string RoomTitle => SelectedRoom.Display;
    public string ScanRange { get => _scanRange; set => Set(ref _scanRange, value); }

    /// <summary>Status line. Stored as a function so it can be re-rendered after a language change.</summary>
    public string Status => _status();

    public bool IsScanning
    {
        get => _isScanning;
        private set { if (Set(ref _isScanning, value)) OnPropertyChanged(nameof(ScanButtonText)); }
    }
    public string ScanButtonText => IsScanning ? L.ScanStop : L.Scan;
    public bool IsEmpty => Devices.Count == 0;

    public ICommand ScanCommand { get; }
    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand DetailsCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand RoomOnCommand { get; }
    public ICommand RoomOffCommand { get; }

    private void SetStatus(Func<string> status)
    {
        _status = status;
        OnPropertyChanged(nameof(Status));
    }

    private string NewDeviceRoom => SelectedRoom.Kind == RoomKind.Named ? SelectedRoom.Name : "";

    private bool MatchesRoom(DeviceViewModel d) => SelectedRoom.Kind switch
    {
        RoomKind.All => true,
        RoomKind.None => string.IsNullOrWhiteSpace(d.Room),
        _ => string.Equals(d.Room.Trim(), SelectedRoom.Name, StringComparison.CurrentCultureIgnoreCase),
    };

    private IEnumerable<string> NamedRooms() => Devices.Select(d => d.Room.Trim())
        .Where(r => r.Length > 0)
        .Distinct(StringComparer.CurrentCultureIgnoreCase)
        .OrderBy(r => r, StringComparer.CurrentCulture);

    private void RebuildRooms()
    {
        var selected = SelectedRoom;
        Rooms.Clear();
        Rooms.Add(new RoomItem(RoomKind.All));
        foreach (var r in NamedRooms()) Rooms.Add(new RoomItem(RoomKind.Named, r));
        if (Devices.Any(d => string.IsNullOrWhiteSpace(d.Room)) && Rooms.Count > 1) Rooms.Add(new RoomItem(RoomKind.None));
        _selectedRoom = Rooms.FirstOrDefault(r => r.SameAs(selected)) ?? Rooms[0];
        View.Refresh();
        OnPropertyChanged(nameof(SelectedRoom));
        OnPropertyChanged(nameof(RoomTitle));
        OnPropertyChanged(nameof(IsEmpty));
    }

    private void SetLanguage(MenuOption option)
    {
        _settings.Language = option.Code;
        SaveSettings();
        L.Current = L.Resolve(option.Code);
        MarkSelected();
    }

    private void SetTheme(MenuOption option)
    {
        _settings.Theme = option.Code;
        SaveSettings();
        ThemeManager.SetPreference(option.Code);
        MarkSelected();
    }

    private void SaveSettings()
    {
        try { _settings.Save(); }
        catch (Exception ex) { ShowError(L.SaveFailed(ex.Message)); }
    }

    private void MarkSelected()
    {
        foreach (var o in LanguageOptions) o.IsSelected = o.Code == (L.IsSupported(_settings.Language) ? _settings.Language : null);
        foreach (var o in ThemeOptions) o.IsSelected = o.Code == (ThemeManager.IsSupported(_settings.Theme) ? _settings.Theme : null);
    }

    private void OnLanguageChanged()
    {
        foreach (var r in Rooms) r.LanguageChanged();
        foreach (var o in LanguageOptions.Concat(ThemeOptions)) o.LanguageChanged();
        foreach (var d in Devices) d.LanguageChanged();
        OnPropertyChanged(nameof(RoomTitle));
        OnPropertyChanged(nameof(ScanButtonText));
        OnPropertyChanged(nameof(Status));
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, L.ErrorCaption, MessageBoxButton.OK, MessageBoxImage.Warning);

    private void Save()
    {
        try { DeviceStore.Save(Devices.Select(d => d.Config)); }
        catch (Exception ex) { ShowError(L.SaveFailed(ex.Message)); }
    }

    private void UpdateStatus()
    {
        if (IsScanning) return;
        SetStatus(() => Devices.Count == 0
            ? L.StatusNoDevices
            : L.StatusDevices(Devices.Count, Devices.Count(d => d.IsOnline)));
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
        var cfg = new DeviceConfig { Room = NewDeviceRoom };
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
        Save();
    }

    private void RemoveDevice(DeviceViewModel? vm)
    {
        if (vm == null) return;
        if (MessageBox.Show(L.ConfirmRemove(vm.Name), "TasmoPanel",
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
        catch (RangeFormatException ex)
        {
            ShowError(ex.PrefixOutOfRange ? L.RangePrefix(ex.Item) : L.RangeInvalid(ex.Item));
            return;
        }
        if (hosts.Count == 0) { ShowError(L.RangeEmpty); return; }

        IsScanning = true;
        _scanCts = new CancellationTokenSource();
        var progress = new Progress<(int done, int total)>(p => SetStatus(() => L.StatusScanning(p.done, p.total)));
        try
        {
            var found = await Discovery.ScanAsync(hosts, progress, _scanCts.Token);
            int added = 0;
            foreach (var cfg in found)
            {
                if (Devices.Any(d => d.Config.Host == cfg.Host)) continue;
                cfg.Room = NewDeviceRoom;
                var vm = new DeviceViewModel(cfg);
                Devices.Add(vm);
                _ = vm.RefreshAsync();
                added++;
            }
            if (added > 0) { RebuildRooms(); Save(); }
            IsScanning = false;
            SetStatus(() => L.StatusScanDone(found.Count, added));
        }
        catch (OperationCanceledException)
        {
            IsScanning = false;
            SetStatus(() => L.StatusScanStopped);
        }
        finally
        {
            IsScanning = false;
            _scanCts.Dispose();
            _scanCts = null;
        }
    }
}
