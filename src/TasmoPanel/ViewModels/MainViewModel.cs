using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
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
    public RoomItem(RoomKind kind, string name = "", Action<RoomItem>? rename = null, Action<RoomItem>? delete = null)
    {
        Kind = kind;
        Name = name;
        RenameCommand = new RelayCommand(_ => rename?.Invoke(this), _ => rename != null);
        DeleteCommand = new RelayCommand(_ => delete?.Invoke(this), _ => delete != null);
    }

    public RoomKind Kind { get; }
    public string Name { get; }
    public bool IsNamed => Kind == RoomKind.Named;

    public string Display => Kind switch
    {
        RoomKind.All => L.RoomAll,
        RoomKind.None => L.RoomNone,
        _ => Name,
    };

    /// <summary>Own commands, because the context menu of a list item cannot reach the window's DataContext.</summary>
    public ICommand RenameCommand { get; }
    public ICommand DeleteCommand { get; }

    public bool SameAs(RoomItem? other) => other != null && other.Kind == Kind &&
        string.Equals(other.Name, Name, StringComparison.CurrentCultureIgnoreCase);

    public void LanguageChanged() => OnPropertyChanged(nameof(Display));
}

/// <summary>Checkable item of a settings submenu (Language, Theme). Code null = follow Windows.</summary>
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

    /// <summary>A separator line instead of a choice.</summary>
    public static MenuOption Separator() => new(null, () => "", _ => { }) { IsSeparator = true };

    public string? Code { get; }
    public bool IsSeparator { get; private init; }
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
    private readonly List<string> _roomNames;
    private RoomItem _selectedRoom = new(RoomKind.All);
    private Func<string> _status = () => "";
    private bool _checkingUpdates;

    public MainViewModel(AppSettings settings)
    {
        _settings = settings;
        var configs = DeviceStore.Load();
        bool sortOnce = !settings.CustomOrder;
        if (sortOnce) configs = DeviceOrder.ByName(configs);
        foreach (var cfg in configs) Devices.Add(CreateDevice(cfg));
        if (sortOnce)
        {
            if (configs.Count > 0) Save();
            settings.CustomOrder = true;
            SaveSettings();
        }
        _roomNames = RoomBook.Merge(settings.Rooms, Devices.Select(d => d.Config));
        if (!settings.Rooms.SequenceEqual(_roomNames))
        {
            // Rooms of older versions existed only on devices; store them so they survive an empty room.
            settings.Rooms = _roomNames.ToList();
            SaveSettings();
        }

        View = CollectionViewSource.GetDefaultView(Devices);
        View.Filter = o => o is DeviceViewModel d && MatchesRoom(d);

        RebuildRooms();

        // Language names are always shown in their own language; only the "follow Windows" item is translated.
        LanguageOptions.Add(new MenuOption(null, () => L.FollowWindowsAs(L.SystemLanguageName), SetLanguage));
        LanguageOptions.Add(MenuOption.Separator());
        foreach (var lang in L.Languages) LanguageOptions.Add(new MenuOption(lang.Code, () => lang.Name, SetLanguage));
        ThemeOptions.Add(new MenuOption(null,
            () => L.FollowWindowsAs(ThemeManager.ReadSystemIsDark() ? L.ThemeDarkLower : L.ThemeLightLower), SetTheme));
        ThemeOptions.Add(MenuOption.Separator());
        ThemeOptions.Add(new MenuOption(ThemeManager.LightCode, () => L.ThemeLight, SetTheme));
        ThemeOptions.Add(new MenuOption(ThemeManager.DarkCode, () => L.ThemeDark, SetTheme));
        MarkSelected();

        AddDevicesCommand = new RelayCommand(_ => ShowAddDevices?.Invoke());
        EditCommand = new RelayCommand(p => EditDevice(p as DeviceViewModel));
        RemoveCommand = new RelayCommand(p => RemoveDevice(p as DeviceViewModel));
        DetailsCommand = new RelayCommand(p => { if (p is DeviceViewModel d) ShowDetails?.Invoke(d); });
        RefreshCommand = new RelayCommand(_ => RefreshAllAsync());
        AddRoomCommand = new RelayCommand(_ => AddRoom());
        RenameRoomCommand = new RelayCommand(_ => RenameRoom(SelectedRoom), _ => SelectedRoom.IsNamed);
        DeleteRoomCommand = new RelayCommand(_ => DeleteRoom(SelectedRoom), _ => SelectedRoom.IsNamed);

        CheckUpdatesCommand = new RelayCommand(_ => CheckUpdatesAsync(), _ => !_checkingUpdates);

        L.LanguageChanged += OnLanguageChanged;
        ThemeManager.SystemThemeChanged += () => ThemeOptions[0].LanguageChanged();
        Devices.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsRoomEmpty));

        _poll.Tick += async (_, _) => await RefreshAllAsync();
        _poll.Start();
        _ = RefreshAllAsync();
        UpdateStatus();
    }

    /// <summary>Opens the add/edit dialog. Set by the view; returns true when the user confirmed.</summary>
    /// <summary>Device dialog: config, room names, relay channel count (0 = unknown).</summary>
    public Func<DeviceConfig, IEnumerable<string>, int, bool>? ShowDeviceDialog { get; set; }

    /// <summary>Opens the detail window of a device. Set by the view.</summary>
    public Action<DeviceViewModel>? ShowDetails { get; set; }

    /// <summary>Opens the Add devices window. Set by the view.</summary>
    public Action? ShowAddDevices { get; set; }

    /// <summary>Asks for a room name: (title, initial text, validation returning an error or null) → name or null. Set by the view.</summary>
    public Func<string, string, Func<string, string?>, string?>? AskRoomName { get; set; }

    /// <summary>Yes/No question. Set by the view.</summary>
    public Func<string, bool>? Confirm { get; set; }

    /// <summary>Question before a protected device is switched off. Set by the view.</summary>
    public Func<string, bool>? ConfirmOff { get; set; }

    /// <summary>Plain message. Set by the view.</summary>
    public Action<string>? ShowInfo { get; set; }

    public ObservableCollection<DeviceViewModel> Devices { get; } = new();
    public ICollectionView View { get; }
    public ObservableCollection<RoomItem> Rooms { get; } = new();
    public ObservableCollection<MenuOption> LanguageOptions { get; } = new();
    public ObservableCollection<MenuOption> ThemeOptions { get; } = new();

    /// <summary>Named rooms, sorted.</summary>
    public IReadOnlyList<string> RoomNames => _roomNames;

    public RoomItem SelectedRoom
    {
        get => _selectedRoom;
        set
        {
            // The ListBox briefly sets null while the room list is rebuilt.
            if (value == null || !Set(ref _selectedRoom, value)) return;
            View.Refresh();
            OnPropertyChanged(nameof(RoomTitle));
            OnPropertyChanged(nameof(IsRoomEmpty));
        }
    }

    public string RoomTitle => SelectedRoom.Display;

    /// <summary>Room for a new device: the selected named room, otherwise none.</summary>
    public string DefaultRoom => SelectedRoom.Kind == RoomKind.Named ? SelectedRoom.Name : "";

    /// <summary>IP range shown in the Add devices window: the last one used, or the PC's own networks.</summary>
    public string ScanRange
    {
        get => string.IsNullOrWhiteSpace(_settings.ScanRange) ? string.Join(", ", Discovery.LocalRanges()) : _settings.ScanRange!;
        set
        {
            if (_settings.ScanRange == value) return;
            _settings.ScanRange = value;
            SaveSettings();
        }
    }

    /// <summary>Status line. Stored as a function so it can be re-rendered after a language change.</summary>
    public string Status => _status();

    public bool IsEmpty => Devices.Count == 0;

    /// <summary>There are devices, but none in the selected room.</summary>
    public bool IsRoomEmpty => Devices.Count > 0 && !Devices.Any(MatchesRoom);

    public ICommand AddDevicesCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand DetailsCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand AddRoomCommand { get; }
    public ICommand RenameRoomCommand { get; }
    public ICommand DeleteRoomCommand { get; }
    public ICommand CheckUpdatesCommand { get; }

    private void SetStatus(Func<string> status)
    {
        _status = status;
        OnPropertyChanged(nameof(Status));
    }

    private bool MatchesRoom(DeviceViewModel d) => SelectedRoom.Kind switch
    {
        RoomKind.All => true,
        RoomKind.None => string.IsNullOrWhiteSpace(d.Room),
        _ => RoomBook.Comparer.Equals(d.Room.Trim(), SelectedRoom.Name),
    };

    private void RebuildRooms(RoomItem? select = null)
    {
        var selected = select ?? SelectedRoom;
        Rooms.Clear();
        Rooms.Add(new RoomItem(RoomKind.All));
        foreach (var r in _roomNames) Rooms.Add(new RoomItem(RoomKind.Named, r, RenameRoom, DeleteRoom));
        if (Devices.Any(d => string.IsNullOrWhiteSpace(d.Room)) && _roomNames.Count > 0) Rooms.Add(new RoomItem(RoomKind.None));
        _selectedRoom = Rooms.FirstOrDefault(r => r.SameAs(selected)) ?? Rooms[0];
        View.Refresh();
        OnPropertyChanged(nameof(SelectedRoom));
        OnPropertyChanged(nameof(RoomTitle));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(IsRoomEmpty));
        CommandManager.InvalidateRequerySuggested();
    }

    // ------------------------------------------------------------ rooms

    /// <summary>Adds a room typed in a device dialog if it is new. Returns true when the list changed.</summary>
    private bool EnsureRoom(string room)
    {
        room = room.Trim();
        if (room.Length == 0 || _roomNames.Contains(room, RoomBook.Comparer)) return false;
        _roomNames.Add(room);
        SortRooms();
        return true;
    }

    private void SortRooms()
    {
        _roomNames.Sort(StringComparer.CurrentCulture);
        _settings.Rooms = _roomNames.ToList();
        SaveSettings();
    }

    /// <summary>Asks for a new room name and adds the room. Returns the name, or null when cancelled.</summary>
    public string? AddRoom(bool select = true)
    {
        var name = AskRoomName?.Invoke(L.AddRoom, "", n => RoomBook.Validate(n, _roomNames))?.Trim();
        if (name == null) return null;
        _roomNames.Add(name);
        SortRooms();
        RebuildRooms(select ? new RoomItem(RoomKind.Named, name) : null);
        return name;
    }

    private void RenameRoom(RoomItem room)
    {
        if (!room.IsNamed) return;
        var name = AskRoomName?.Invoke(L.RenameRoom, room.Name, n => RoomBook.Validate(n, _roomNames, room.Name))?.Trim();
        if (name == null || name == room.Name) return;
        _roomNames.RemoveAll(r => RoomBook.Comparer.Equals(r, room.Name));
        _roomNames.Add(name);
        SortRooms();
        if (RoomBook.Move(Devices.Select(d => d.Config), room.Name, name) > 0) Save();
        foreach (var d in Devices) d.RoomChanged();
        RebuildRooms(room.SameAs(SelectedRoom) ? new RoomItem(RoomKind.Named, name) : null);
    }

    private void DeleteRoom(RoomItem room)
    {
        if (!room.IsNamed) return;
        int count = Devices.Count(d => RoomBook.Comparer.Equals(d.Room.Trim(), room.Name));
        var question = count == 0 ? L.ConfirmDeleteEmptyRoom(room.Name) : L.ConfirmDeleteRoom(room.Name, count);
        if (Confirm?.Invoke(question) != true) return;
        _roomNames.RemoveAll(r => RoomBook.Comparer.Equals(r, room.Name));
        SortRooms();
        if (RoomBook.Move(Devices.Select(d => d.Config), room.Name, "") > 0) Save();
        foreach (var d in Devices) d.RoomChanged();
        RebuildRooms(room.SameAs(SelectedRoom) ? new RoomItem(RoomKind.All) : null);
    }

    /// <summary>Sets the icon of one channel, or of the whole device when it has a single channel.</summary>
    public void SetChannelIcon(ChannelViewModel channel, DeviceIcon? icon)
    {
        var device = channel.Device;
        if (device.Channels.Count > 1) device.Config.SetChannelIcon(channel.Index, icon);
        else if (icon is { } own) device.Config.SetDeviceIcon(own);
        device.IconsChanged();
        Save();
    }

    /// <summary>Sets the icon of the whole device (all channels without their own icon).</summary>
    public void SetDeviceIcon(DeviceViewModel device, DeviceIcon icon)
    {
        device.Config.SetDeviceIcon(icon);
        device.IconsChanged();
        Save();
    }

    /// <summary>Puts a dragged card right before or after another card (see <see cref="DeviceOrder.Move"/>) and saves.</summary>
    public void MoveCard(DeviceViewModel card, DeviceViewModel target, bool after, bool stack)
    {
        if (DeviceOrder.Move(Devices, card, target, after, stack, d => d.NewRow, (d, v) => d.NewRow = v, Devices.Move))
            Save();
    }

    /// <summary>Moves one device to a room ("" = no room).</summary>
    public void MoveToRoom(DeviceViewModel device, string room)
    {
        if (RoomBook.Comparer.Equals(device.Room.Trim(), room)) return;
        device.Config.Room = room;
        device.RoomChanged();
        Save();
        RebuildRooms();
    }

    // ------------------------------------------------------------ settings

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

    /// <summary>Settings → Check for updates. Only on request; the app never checks on its own.</summary>
    private async Task CheckUpdatesAsync()
    {
        if (_checkingUpdates) return;
        _checkingUpdates = true;
        UpdateStatus();
        Version? latest = null;
        try { latest = await UpdateChecker.GetLatestAsync(); }
        catch (Exception) { /* offline, GitHub error or unexpected answer: reported below */ }
        _checkingUpdates = false;
        UpdateStatus();
        CommandManager.InvalidateRequerySuggested();

        var current = UpdateChecker.Current;
        if (latest == null) ShowInfo?.Invoke(L.UpdateFailed);
        else if (latest <= current) ShowInfo?.Invoke(L.UpdateNone(current.ToString()));
        else if (Confirm?.Invoke(L.UpdateAvailable(latest.ToString(), current.ToString())) == true)
        {
            try { Process.Start(new ProcessStartInfo(UpdateChecker.ReleasePage) { UseShellExecute = true }); }
            catch (Exception ex) { ShowError(L.ErrOther(ex.Message)); }
        }
    }

    private void MarkSelected()
    {
        foreach (var o in LanguageOptions) o.IsSelected = !o.IsSeparator && o.Code == (L.IsSupported(_settings.Language) ? _settings.Language : null);
        foreach (var o in ThemeOptions) o.IsSelected = !o.IsSeparator && o.Code == (ThemeManager.IsSupported(_settings.Theme) ? _settings.Theme : null);
    }

    private void OnLanguageChanged()
    {
        foreach (var r in Rooms) r.LanguageChanged();
        foreach (var o in LanguageOptions.Concat(ThemeOptions)) o.LanguageChanged();
        foreach (var d in Devices) d.LanguageChanged();
        OnPropertyChanged(nameof(RoomTitle));
        OnPropertyChanged(nameof(Status));
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, L.ErrorCaption, MessageBoxButton.OK, MessageBoxImage.Warning);

    // ------------------------------------------------------------ devices

    private void Save()
    {
        try { DeviceStore.Save(Devices.Select(d => d.Config)); }
        catch (Exception ex) { ShowError(L.SaveFailed(ex.Message)); }
    }

    private void UpdateStatus()
    {
        SetStatus(() => _checkingUpdates
            ? L.UpdateChecking
            : Devices.Count == 0
            ? L.StatusNoDevices
            : L.StatusDevices(Devices.Count, Devices.Count(d => d.IsOnline)));
    }

    private DeviceViewModel CreateDevice(DeviceConfig config) =>
        new(config) { ConfirmOff = question => ConfirmOff?.Invoke(question) == true };

    private async Task RefreshAllAsync()
    {
        await Task.WhenAll(Devices.ToList().Select(d => d.RefreshAsync()));
        UpdateStatus();
    }

    /// <summary>True when a device with this host is already in the list.</summary>
    public bool IsKnownHost(string host) =>
        Devices.Any(d => string.Equals(d.Config.Host, host, StringComparison.OrdinalIgnoreCase));

    /// <summary>Adds devices found by a scan; hosts already in the list are skipped. Returns how many were added.</summary>
    public int AddDevices(IEnumerable<DeviceConfig> configs, string room)
    {
        int added = 0;
        foreach (var cfg in configs)
        {
            if (IsKnownHost(cfg.Host)) continue;
            cfg.Room = room;
            var vm = CreateDevice(cfg);
            Devices.Add(vm);
            _ = vm.RefreshAsync();
            added++;
        }
        if (added == 0) return 0;
        EnsureRoom(room);
        RebuildRooms();
        Save();
        UpdateStatus();
        return added;
    }

    /// <summary>Opens the device dialog for a new device. Returns the added device's config, or null.</summary>
    public DeviceConfig? AddDeviceManually(string room)
    {
        var cfg = new DeviceConfig { Room = room };
        if (ShowDeviceDialog?.Invoke(cfg, _roomNames, 0) != true) return null;
        var vm = CreateDevice(cfg);
        Devices.Add(vm);
        EnsureRoom(cfg.Room);
        RebuildRooms();
        Save();
        UpdateStatus();
        _ = vm.RefreshAsync();
        return cfg;
    }

    private void EditDevice(DeviceViewModel? vm)
    {
        if (vm == null) return;
        if (ShowDeviceDialog?.Invoke(vm.Config, _roomNames, vm.Channels.Count) != true) return;
        vm.ConfigChanged();
        EnsureRoom(vm.Config.Room);
        RebuildRooms();
        Save();
    }

    private void RemoveDevice(DeviceViewModel? vm)
    {
        if (vm == null) return;
        if (Confirm?.Invoke(L.ConfirmRemove(vm.Name)) != true) return;
        int index = Devices.IndexOf(vm);
        if (vm.NewRow && index + 1 < Devices.Count) Devices[index + 1].NewRow = true; // keep the row it started
        Devices.Remove(vm);
        RebuildRooms();
        Save();
        UpdateStatus();
    }
}
