using System.Collections.ObjectModel;
using System.Windows.Input;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.ViewModels;

public class ChannelViewModel : ObservableObject
{
    private bool _isOn;

    public ChannelViewModel(DeviceViewModel owner, int index, int count)
    {
        Index = index;
        Label = count > 1 ? $"{index + 1}" : "";
        ToggleCommand = new RelayCommand(_ => owner.SetPowerAsync(Index, !IsOn));
    }

    public int Index { get; }
    public string Label { get; }
    public bool IsOn { get => _isOn; set => Set(ref _isOn, value); }
    public ICommand ToggleCommand { get; }
}

public class DeviceViewModel : ObservableObject
{
    public static readonly string[] Palette =
        { "#FFFFFF", "#FFD8A8", "#FF3B30", "#FF9500", "#FFCC00", "#34C759", "#00C7BE", "#007AFF", "#AF52DE", "#FF2D55" };

    private DeviceDriver _driver;
    private bool _isOnline;
    private bool _hasLoaded;
    private string? _error;
    private int _dimmer;
    private bool _hasDimmer;
    private bool _hasColor;
    private bool _busy;
    private bool _applyingState;
    private IReadOnlyList<SensorValue> _sensors = Array.Empty<SensorValue>();

    public DeviceViewModel(DeviceConfig config)
    {
        Config = config;
        _driver = DeviceDriver.Create(config);
        SetColorCommand = new RelayCommand(p => SetColorAsync(p as string ?? "#FFFFFF"));
    }

    public DeviceConfig Config { get; }
    public string Name => Config.Name;
    public string Room => Config.Room;
    public string Subtitle => $"{Config.Host} · {KindLabel}";
    public string KindLabel => Config.Kind switch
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
    public string? Error { get => _error; private set => Set(ref _error, value); }
    public bool AnyOn => Channels.Any(c => c.IsOn);
    public bool HasDimmer { get => _hasDimmer; private set => Set(ref _hasDimmer, value); }
    public bool HasColor { get => _hasColor; private set => Set(ref _hasColor, value); }
    public IReadOnlyList<SensorValue> Sensors { get => _sensors; private set => Set(ref _sensors, value); }

    /// <summary>Bound to the slider (with a binding delay), so it is sent once the user stops dragging.</summary>
    public int Dimmer
    {
        get => _dimmer;
        set
        {
            if (!Set(ref _dimmer, value) || _applyingState) return;
            _ = RunAsync(() => _driver.SetDimmerAsync(value));
        }
    }

    /// <summary>Called after the config was edited (host or type may have changed).</summary>
    public void ConfigChanged()
    {
        _driver = DeviceDriver.Create(Config);
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Room));
        OnPropertyChanged(nameof(Subtitle));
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
            Error = null;
        }
        catch (Exception ex)
        {
            IsOnline = false;
            Error = ex is TaskCanceledException ? "Zařízení neodpovídá" : ex.Message;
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
        if (channel < Channels.Count) Channels[channel].IsOn = on; // optimistic
        OnPropertyChanged(nameof(AnyOn));
        return RunAsync(() => _driver.SetPowerAsync(channel, on));
    }

    public async Task SetAllAsync(bool on)
    {
        if (!IsOnline) return;
        for (int i = 0; i < Channels.Count; i++) await SetPowerAsync(i, on);
    }

    private Task SetColorAsync(string hex) => RunAsync(() => _driver.SetColorAsync(hex));

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
            Error = null;
        }
        catch (Exception ex)
        {
            Error = ex is TaskCanceledException ? "Zařízení neodpovídá" : ex.Message;
        }
        await Task.Delay(250);
        await RefreshAsync();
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
            Sensors = state.Sensors;
        }
        finally
        {
            _applyingState = false;
        }
    }
}
