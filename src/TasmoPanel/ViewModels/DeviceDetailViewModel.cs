using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using TasmoPanel.Localization;
using TasmoPanel.Models;
using TasmoPanel.Services;

namespace TasmoPanel.ViewModels;

public record InfoRow(string Label, string Value);

/// <summary>One energy value; counters that can be reset carry a command.</summary>
public record EnergyRow(string Label, string Value, ICommand? Reset);

/// <summary>Button of a segmented choice (action, mode, power-on state, output, day).</summary>
public class SegmentOption : ObservableObject
{
    private readonly Func<string> _display;
    private bool _isSelected;

    public SegmentOption(int value, Func<string> display, Action<SegmentOption> select)
    {
        Value = value;
        _display = display;
        SelectCommand = new RelayCommand(_ => select(this));
    }

    public int Value { get; }
    public string Display => _display();
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }
    public ICommand SelectCommand { get; }
    public void LanguageChanged() => OnPropertyChanged(nameof(Display));
}

public class TimerRow
{
    public TimerRow(TasmotaTimer timer, int outputs, ICommand edit, ICommand delete)
    {
        Timer = timer;
        Title = $"#{timer.Index}  " + TimerText.When(timer);
        Summary = TimerText.Summary(timer, outputs);
        IsEnabled = timer.Enable != 0;
        EditCommand = edit;
        DeleteCommand = delete;
    }

    public TasmotaTimer Timer { get; }
    public string Title { get; }
    public string Summary { get; }
    public bool IsEnabled { get; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
}

/// <summary>Localized descriptions of Tasmota timers.</summary>
public static class TimerText
{
    /// <summary>Display order Monday..Sunday (Tasmota stores Sunday first).</summary>
    public static readonly DayOfWeek[] WeekOrder =
        { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday };

    public static string DayName(DayOfWeek d) => L.Get("Day." + d.ToString()[..3]);

    public static string ActionName(int action) => action switch
    {
        0 => L.Get("ActionOff"),
        1 => L.Get("ActionOn"),
        2 => L.Get("ActionToggle"),
        _ => L.Get("ActionRule"),
    };

    public static string When(TasmotaTimer t) => (TimerMode)t.Mode switch
    {
        TimerMode.Sunrise => $"{L.Get("TimerSunrise")} {Offset(t.Time)}",
        TimerMode.Sunset => $"{L.Get("TimerSunset")} {Offset(t.Time)}",
        _ => t.Time,
    };

    private static string Offset(string time) => time.StartsWith('-') ? time : "+" + time;

    public static string Days(TasmotaTimer t)
    {
        var active = WeekOrder.Where(t.DayActive).ToList();
        if (active.Count == 7) return L.Get("TimerEveryDay");
        if (active.Count == 0) return L.Get("TimerNoDays");
        return string.Join(" ", active.Select(DayName));
    }

    public static string Summary(TasmotaTimer t, int outputs)
    {
        var parts = new List<string> { Days(t), ActionName(t.Action) };
        if (outputs > 1) parts.Add(L.TimerOutput(t.Output));
        if (t.Repeat == 0) parts.Add(L.Get("TimerOnce"));
        if (t.Window > 0) parts.Add($"± {t.Window} min");
        if (t.Enable == 0) parts.Add(L.Get("TimerDisabled"));
        return string.Join(" · ", parts);
    }
}

/// <summary>Detail window of one device: overview, energy, timers, device settings and information.</summary>
public class DeviceDetailViewModel : ObservableObject, IDisposable
{
    private static readonly int[] PowerOnStates = { 0, 1, 2, 3, 4 };

    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromSeconds(10) };
    private readonly TasmotaDriver? _tasmota;
    private TasmotaDetails? _details;
    private bool _loading;
    private bool _busy;
    private bool _applying;
    private Exception? _error;
    private string? _message;
    private bool _powerLocked;
    private bool _timersEnabled;
    private string _latitude = "";
    private string _longitude = "";
    private bool _locationLoaded;

    public DeviceDetailViewModel(DeviceViewModel device)
    {
        Device = device;
        _tasmota = device.Config.Kind == DeviceKind.Tasmota ? new TasmotaDriver(device.Config) : null;

        foreach (var v in PowerOnStates)
            PowerOnStateOptions.Add(new SegmentOption(v, () => L.Get($"Pos.{v}"), o => _ = SetPowerOnStateAsync(o.Value)));

        AddTimerCommand = new RelayCommand(_ => EditTimer(null), _ => FreeSlot() != null && !_busy);
        SaveLocationCommand = new RelayCommand(_ => SaveLocationAsync());
        OpenWebCommand = new RelayCommand(_ => OpenWeb());
        RestartCommand = new RelayCommand(_ => RestartAsync());
        RefreshCommand = new RelayCommand(_ => LoadAsync());

        L.LanguageChanged += OnLanguageChanged;
        _poll.Tick += async (_, _) => await LoadAsync();
        _poll.Start();
        _ = LoadAsync();
    }

    /// <summary>Shows the timer editor; set by the view. Returns the edited timer or null when cancelled.</summary>
    public Func<TasmotaTimer, int, TasmotaTimer?>? EditTimerDialog { get; set; }

    /// <summary>Asks the user to confirm; set by the view.</summary>
    public Func<string, bool> Confirm { get; set; } = _ => false;

    public DeviceViewModel Device { get; }
    public bool IsTasmota => _tasmota != null;
    public bool IsNotTasmota => _tasmota == null;
    public bool IsLoaded => _details != null;
    public bool IsLoading => _loading && _details == null;
    public string? Error => _error == null ? null : L.DescribeError(_error);
    public string? Message { get => _message; private set => Set(ref _message, value); }

    public ObservableCollection<InfoRow> Info { get; } = new();
    public ObservableCollection<EnergyRow> Energy { get; } = new();
    public bool HasEnergy => Energy.Count > 0;
    public ObservableCollection<TimerRow> Timers { get; } = new();
    public bool HasNoTimers => IsLoaded && Timers.Count == 0;
    public ObservableCollection<SegmentOption> PowerOnStateOptions { get; } = new();

    public string DeviceTime => _details?.DeviceTime ?? "";
    public string SunTimes => _details is { Sunrise.Length: > 0 } d ? L.SunTimes(d.Sunrise!, d.Sunset ?? "") : "";

    public bool PowerLocked
    {
        get => _powerLocked;
        set
        {
            if (!Set(ref _powerLocked, value) || _applying) return;
            _ = RunAsync(t => t.SetPowerLockAsync(value));
        }
    }

    public bool TimersEnabled
    {
        get => _timersEnabled;
        set
        {
            if (!Set(ref _timersEnabled, value) || _applying) return;
            _ = RunAsync(t => t.SetTimersEnabledAsync(value));
        }
    }

    public string Latitude { get => _latitude; set => Set(ref _latitude, value); }
    public string Longitude { get => _longitude; set => Set(ref _longitude, value); }

    public ICommand AddTimerCommand { get; }
    public ICommand SaveLocationCommand { get; }
    public ICommand OpenWebCommand { get; }
    public ICommand RestartCommand { get; }
    public ICommand RefreshCommand { get; }

    public void Dispose()
    {
        _poll.Stop();
        L.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        foreach (var o in PowerOnStateOptions) o.LanguageChanged();
        if (_details != null) Apply(_details);
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(SunTimes));
    }

    private async Task LoadAsync()
    {
        if (_tasmota == null || _loading || _busy) return;
        _loading = true;
        OnPropertyChanged(nameof(IsLoading));
        try
        {
            var details = await _tasmota.GetDetailsAsync();
            _error = null;
            Apply(details);
        }
        catch (Exception ex)
        {
            _error = ex;
        }
        finally
        {
            _loading = false;
            OnPropertyChanged(nameof(IsLoading));
            OnPropertyChanged(nameof(Error));
        }
    }

    private void Apply(TasmotaDetails d)
    {
        _details = d;
        _applying = true;
        try
        {
            Replace(Info, d.Info.Select(kv => new InfoRow(L.Get("Info." + kv.Key),
                // Timezone 99 means "use the TimeStd / TimeDst rules" (summer time), not an offset.
                kv.Key == "Timezone" && kv.Value == "99" ? L.Get("TimezoneRules") : kv.Value)));
            Replace(Energy, EnergyRows(d.Energy));
            var outputs = Math.Max(1, Device.Channels.Count);
            Replace(Timers, d.Timers.Where(t => t.IsUsed).Select(t => new TimerRow(t, outputs,
                new RelayCommand(_ => EditTimer(t)), new RelayCommand(_ => DeleteTimerAsync(t)))));

            PowerLocked = d.PowerLocked;
            TimersEnabled = d.TimersEnabled;
            foreach (var o in PowerOnStateOptions) o.IsSelected = o.Value == d.PowerOnState;
            if (!_locationLoaded && d.Latitude.HasValue && d.Longitude.HasValue)
            {
                Latitude = d.Latitude.Value.ToString("0.######", CultureInfo.CurrentCulture);
                Longitude = d.Longitude.Value.ToString("0.######", CultureInfo.CurrentCulture);
                _locationLoaded = true;
            }
        }
        finally
        {
            _applying = false;
        }
        OnPropertyChanged(nameof(IsLoaded));
        OnPropertyChanged(nameof(HasEnergy));
        OnPropertyChanged(nameof(HasNoTimers));
        OnPropertyChanged(nameof(DeviceTime));
        OnPropertyChanged(nameof(SunTimes));
        CommandManager.InvalidateRequerySuggested();
    }

    private IEnumerable<EnergyRow> EnergyRows(EnergyDetails? e)
    {
        if (e == null) yield break;
        string F(double? v, string fmt, string unit) => v.HasValue ? v.Value.ToString(fmt, CultureInfo.CurrentCulture) + unit : "";
        EnergyRow? Row(string key, string value, EnergyCounter? counter = null, string? label = null) =>
            value.Length == 0 ? null : new EnergyRow(label ?? L.Get("Energy." + key), value,
                counter is { } c ? new RelayCommand(_ => ResetEnergyAsync(c, label ?? L.Get("Energy." + key))) : null);

        var rows = new[]
        {
            Row("Power", F(e.Power, "0.#", " W")),
            Row("ApparentPower", F(e.ApparentPower, "0.#", " VA")),
            Row("ReactivePower", F(e.ReactivePower, "0.#", " var")),
            Row("Factor", F(e.Factor, "0.00", "")),
            Row("Voltage", F(e.Voltage, "0", " V")),
            Row("Current", F(e.Current, "0.000", " A")),
            Row("Today", F(e.Today, "0.000", " kWh"), EnergyCounter.Today),
            Row("Yesterday", F(e.Yesterday, "0.000", " kWh"), EnergyCounter.Yesterday),
            Row("Total", F(e.Total, "0.000", " kWh"), EnergyCounter.Total,
                string.IsNullOrEmpty(e.TotalStartTime) ? L.Get("Energy.Total") : L.EnergyTotalSince(e.TotalStartTime!)),
        };
        foreach (var r in rows) if (r != null) yield return r;
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var i in items) target.Add(i);
    }

    private TasmotaTimer? FreeSlot() => _details?.Timers.FirstOrDefault(t => !t.IsUsed);

    /// <summary>Runs a device command, shows failures, then reloads everything.</summary>
    private async Task RunAsync(Func<TasmotaDriver, Task> action, string? doneMessage = null)
    {
        if (_tasmota == null) return;
        _busy = true;
        Message = null;
        try
        {
            await action(_tasmota);
            Message = doneMessage;
        }
        catch (Exception ex)
        {
            Message = L.DescribeError(ex);
        }
        finally
        {
            _busy = false;
        }
        while (_loading) await Task.Delay(50); // a poll may be running; reload after it, not instead of it
        await LoadAsync();
        _ = Device.RefreshAsync(); // keep the card in the main window in sync
    }

    private void EditTimer(TasmotaTimer? timer)
    {
        var slot = timer ?? FreeSlot();
        if (slot == null || EditTimerDialog == null) return;
        var draft = slot.Clone();
        if (timer == null)
        {
            // Sensible defaults for a new timer: enabled, every day, repeat, switch on.
            draft.Enable = 1; draft.Days = "1111111"; draft.Repeat = 1; draft.Action = 1; draft.Time = "07:00";
        }
        var edited = EditTimerDialog(draft, Math.Max(1, Device.Channels.Count));
        if (edited != null) _ = RunAsync(t => t.SetTimerAsync(edited));
    }

    private Task DeleteTimerAsync(TasmotaTimer timer) =>
        Confirm(L.ConfirmDeleteTimer(timer.Index)) ? RunAsync(t => t.ClearTimerAsync(timer.Index)) : Task.CompletedTask;

    private Task SetPowerOnStateAsync(int value)
    {
        foreach (var o in PowerOnStateOptions) o.IsSelected = o.Value == value;
        return RunAsync(t => t.SetPowerOnStateAsync(value));
    }

    private Task ResetEnergyAsync(EnergyCounter counter, string label) =>
        Confirm(L.ConfirmResetEnergy(label, Device.Name)) ? RunAsync(t => t.ResetEnergyAsync(counter)) : Task.CompletedTask;

    private Task SaveLocationAsync()
    {
        if (!TryParse(Latitude, out var lat) || !TryParse(Longitude, out var lon) || Math.Abs(lat) > 90 || Math.Abs(lon) > 180)
        {
            Message = L.Get("ErrLocation");
            return Task.CompletedTask;
        }
        return RunAsync(t => t.SetLocationAsync(lat, lon), L.Get("LocationSaved"));
    }

    /// <summary>Accepts both decimal comma and point, whatever the Windows locale.</summary>
    private static bool TryParse(string text, out double value) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private void OpenWeb()
    {
        try { Process.Start(new ProcessStartInfo($"http://{Device.Config.Host}/") { UseShellExecute = true }); }
        catch (Exception ex) { Message = L.DescribeError(ex); }
    }

    private Task RestartAsync() =>
        Confirm(L.ConfirmRestart(Device.Name)) ? RunAsync(t => t.RestartAsync()) : Task.CompletedTask;
}
