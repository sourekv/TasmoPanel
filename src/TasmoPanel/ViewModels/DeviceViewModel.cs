using System.Collections.ObjectModel;
using System.Windows.Input;
using TasmoPanel.Localization;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.ViewModels;

public class ChannelViewModel : ObservableObject
{
    private readonly DeviceViewModel _owner;
    private bool _isOn;

    public ChannelViewModel(DeviceViewModel owner, int index, int count)
    {
        _owner = owner;
        Index = index;
        Label = count > 1 ? $"{index + 1}" : "";
        ToggleCommand = new RelayCommand(_ => owner.SetPowerAsync(Index, !IsOn));
    }

    public int Index { get; }
    public string Label { get; }
    public bool IsOn { get => _isOn; set => Set(ref _isOn, value); }
    public ICommand ToggleCommand { get; }
    public DeviceViewModel Device => _owner;
    /// <summary>Picture on the power button: the channel's own icon or the device icon.</summary>
    public DeviceIcon Icon => _owner.Config.IconFor(Index);
    /// <summary>Accessible name and tooltip of the power button, e.g. "Socket 2".</summary>
    public string ToolTip => string.IsNullOrEmpty(Label) ? L.Icon(Icon) : $"{L.Icon(Icon)} {Label}";

    public void IconChanged()
    {
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(ToolTip));
    }
}

public class DeviceViewModel : ObservableObject
{
    public static readonly string[] Palette =
        { "#FFFFFF", "#FFD8A8", "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#00C7BE", "#007AFF", "#AF52DE", "#FF2D55" };

    private DeviceDriver _driver;
    private bool _isOnline;
    private bool _hasLoaded;
    private Exception? _error;
    private int _dimmer;
    private bool _hasDimmer;
    private bool _hasColor;
    private bool _busy;
    private bool _applyingState;
    private IReadOnlyList<SensorValue> _sensorValues = Array.Empty<SensorValue>();

    public DeviceViewModel(DeviceConfig config)
    {
        Config = config;
        _driver = DeviceDriver.Create(config);
        SetColorCommand = new RelayCommand(p => SetColorAsync(p as string ?? "#FFFFFF"));
    }

    /// <summary>Re-raises texts composed in this view model after the UI language changed.</summary>
    public void LanguageChanged()
    {
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(Sensors));
        IconsChanged();
    }

    /// <summary>Called after the device icon or a channel icon in the config changed.</summary>
    public void IconsChanged()
    {
        foreach (var channel in Channels) channel.IconChanged();
    }

    public DeviceConfig Config { get; }

    /// <summary>Asks the user before a device with <see cref="DeviceConfig.ConfirmOff"/> is switched off.</summary>
    public Func<string, bool>? ConfirmOff { get; init; }

    private bool MaySwitchOff(string name) => !Config.ConfirmOff || ConfirmOff?.Invoke(L.ConfirmSwitchOff(name)) == true;

    public string Name => Config.Name;
    public string Room => Config.Room;
    public string Subtitle => $"{Config.Host} · {KindLabel}";
    public string KindLabel => KindName(Config.Kind);
    public static string KindName(DeviceKind kind) => kind switch
    {
        DeviceKind.ShellyGen1 => "Shelly Gen1",
        DeviceKind.ShellyGen2 => "Shelly Gen2+",
        _ => "Tasmota",
    };

    public ObservableCollection<ChannelViewModel> Channels { get; } = new();
    public IReadOnlyList<string> Colors => Palette;
    public ICommand SetColorCommand { get; }

    public bool IsOnline { get => _isOnline; private set { if (Set(ref _isOnline, value)) OnPropertyChanged(nameof(IsOffline)); } }
    public bool IsOffline => _hasLoaded && !_isOnline;
    /// <summary>Localized description of the last failure, or null.</summary>
    public string? Error => _error == null ? null : L.DescribeError(_error);
    public bool AnyOn => Channels.Any(c => c.IsOn);
    public bool HasDimmer { get => _hasDimmer; private set => Set(ref _hasDimmer, value); }
    public bool HasColor { get => _hasColor; private set => Set(ref _hasColor, value); }
    /// <summary>Only Tasmota devices have timers and device settings in the detail window.</summary>
    public bool IsTasmota => Config.Kind == DeviceKind.Tasmota;
    /// <summary>Sensor rows with translated labels.</summary>
    public IReadOnlyList<SensorRow> Sensors => _sensorValues
        .Select(v => new SensorRow(
            string.Join(" ", new[] { v.Source, L.Sensor(v.Field), v.Index?.ToString() }.Where(x => !string.IsNullOrEmpty(x))),
            v.Value))
        .ToList();

    /// <summary>Bound to the slider (with a binding delay), so it is sent once the user stops dragging.</summary>
    public int Dimmer
    {
        get => _dimmer;
        set
        {
            int previous = _dimmer;
            if (!Set(ref _dimmer, value) || _applyingState) return;
            _ = SendDimmerAsync(value, previous);
        }
    }

    /// <summary>Brightness 0 switches the light off, so a protected device asks first.</summary>
    private async Task SendDimmerAsync(int value, int previous)
    {
        if (value == 0 && Config.ConfirmOff)
        {
            await Task.Yield(); // let the slider finish its update before a modal question
            if (!MaySwitchOff(Name))
            {
                Set(ref _dimmer, previous, nameof(Dimmer));
                return;
            }
        }
        await RunAsync(() => _driver.SetDimmerAsync(value));
    }

    /// <summary>The card starts a new row (row break, set by dragging cards).</summary>
    public bool NewRow
    {
        get => Config.NewRow;
        set
        {
            if (Config.NewRow == value) return;
            Config.NewRow = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Called after only the room in the config changed.</summary>
    public void RoomChanged() => OnPropertyChanged(nameof(Room));

    /// <summary>Called after the config was edited (host or type may have changed).</summary>
    public void ConfigChanged()
    {
        _driver = DeviceDriver.Create(Config);
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Room));
        OnPropertyChanged(nameof(Subtitle));
        OnPropertyChanged(nameof(IsTasmota));
        IconsChanged();
        _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var state = await _driver.GetStateAsync();
            Apply(state);
            IsOnline = true;
            SetError(null);
        }
        catch (Exception ex)
        {
            IsOnline = false;
            SetError(ex);
        }
        finally
        {
            _busy = false;
            _hasLoaded = true;
            OnPropertyChanged(nameof(IsOffline));
        }
    }

    public Task SetPowerAsync(int channel, bool on)
    {
        if (!on && !MaySwitchOff(Channels.Count > 1 ? $"{Name} – {L.IconForChannel(channel + 1)}" : Name)) return Task.CompletedTask;
        if (channel < Channels.Count) Channels[channel].IsOn = on; // optimistic
        OnPropertyChanged(nameof(AnyOn));
        return RunAsync(() => _driver.SetPowerAsync(channel, on));
    }

    private Task SetColorAsync(string hex) => RunAsync(() => _driver.SetColorAsync(hex));

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
            SetError(null);
        }
        catch (Exception ex)
        {
            SetError(ex);
        }
        await Task.Delay(250);
        await RefreshAsync();
    }

    private void SetError(Exception? ex)
    {
        _error = ex;
        OnPropertyChanged(nameof(Error));
    }

    private void Apply(DeviceState state)
    {
        _applyingState = true;
        try
        {
            if (Channels.Count != state.Power.Count)
            {
                Channels.Clear();
                for (int i = 0; i < state.Power.Count; i++) Channels.Add(new ChannelViewModel(this, i, state.Power.Count));
            }
            for (int i = 0; i < state.Power.Count; i++) Channels[i].IsOn = state.Power[i];
            OnPropertyChanged(nameof(AnyOn));

            HasDimmer = state.Dimmer.HasValue;
            if (state.Dimmer.HasValue) Dimmer = state.Dimmer.Value;
            HasColor = !string.IsNullOrEmpty(state.Color) && state.Color.Length >= 6;
            _sensorValues = state.Sensors;
            OnPropertyChanged(nameof(Sensors));
        }
        finally
        {
            _applyingState = false;
        }
    }
}

public record SensorRow(string Label, string Value);
