using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using TasmoPanel.Localization;
using TasmoPanel.Models;

namespace TasmoPanel.ViewModels;

/// <summary>Editor of one Tasmota timer (TimerDialog).</summary>
public class TimerEditViewModel : ObservableObject
{
    private static readonly Regex TimePattern = new(@"^(-?)(\d{1,2}):(\d{2})$");

    private readonly TasmotaTimer _timer;
    private bool _enabled;
    private bool _repeat;
    private string _time;
    private string _window;
    private string? _error;

    public TimerEditViewModel(TasmotaTimer timer, int outputs)
    {
        _timer = timer.Clone();
        _enabled = timer.Enable != 0;
        _repeat = timer.Repeat != 0;
        _time = timer.Time;
        _window = timer.Window.ToString(CultureInfo.InvariantCulture);

        // "Rule" is only offered when the timer already uses it (it needs rules set up on the device).
        foreach (var a in timer.Action == (int)TimerAction.Rule ? new[] { 0, 1, 2, 3 } : new[] { 0, 1, 2 })
            ActionOptions.Add(new SegmentOption(a, () => TimerText.ActionName(a), o => Select(ActionOptions, o)));
        ModeOptions.Add(new SegmentOption(0, () => L.Get("TimerModeTime"), SelectMode));
        ModeOptions.Add(new SegmentOption(1, () => L.Get("TimerSunrise"), SelectMode));
        ModeOptions.Add(new SegmentOption(2, () => L.Get("TimerSunset"), SelectMode));
        for (int i = 1; i <= Math.Max(1, outputs); i++)
        {
            var n = i; // capture a copy, not the loop variable
            OutputOptions.Add(new SegmentOption(n, () => L.TimerOutput(n), o => Select(OutputOptions, o)));
        }
        foreach (var day in TimerText.WeekOrder)
        {
            var d = day;
            DayOptions.Add(new SegmentOption((int)d, () => TimerText.DayName(d), o => o.IsSelected = !o.IsSelected)
                { IsSelected = timer.DayActive(d) });
        }

        Mark(ActionOptions, timer.Action);
        Mark(ModeOptions, timer.Mode);
        Mark(OutputOptions, Math.Clamp(timer.Output, 1, OutputOptions.Count));
        HasOutputs = outputs > 1;
    }

    public string Heading => L.TimerHeading(_timer.Index);
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public bool Repeat { get => _repeat; set => Set(ref _repeat, value); }
    public string Time { get => _time; set => Set(ref _time, value); }
    public string Window { get => _window; set => Set(ref _window, value); }
    public string? Error { get => _error; private set => Set(ref _error, value); }
    public bool HasOutputs { get; }

    public ObservableCollection<SegmentOption> ActionOptions { get; } = new();
    public ObservableCollection<SegmentOption> ModeOptions { get; } = new();
    public ObservableCollection<SegmentOption> OutputOptions { get; } = new();
    public ObservableCollection<SegmentOption> DayOptions { get; } = new();

    private int Mode => ModeOptions.First(o => o.IsSelected).Value;

    /// <summary>"Time" for a fixed time, "Offset" for sunrise / sunset.</summary>
    public string TimeLabel => Mode == 0 ? L.Get("TimerTime") : L.Get("TimerOffset");

    private static void Select(IEnumerable<SegmentOption> options, SegmentOption selected)
    {
        foreach (var o in options) o.IsSelected = o == selected;
    }

    private static void Mark(IEnumerable<SegmentOption> options, int value)
    {
        var list = options.ToList();
        var match = list.FirstOrDefault(o => o.Value == value) ?? list[0];
        Select(list, match);
    }

    private void SelectMode(SegmentOption option)
    {
        var wasTime = Mode == 0;
        Select(ModeOptions, option);
        var isTime = Mode == 0;
        if (wasTime != isTime)
        {
            // A clock time makes no sense as an offset and vice versa: start from a neutral value.
            Time = isTime ? "07:00" : "00:00";
        }
        OnPropertyChanged(nameof(TimeLabel));
    }

    /// <summary>Validates the input; returns the timer to save, or null and sets <see cref="Error"/>.</summary>
    public TasmotaTimer? Build()
    {
        var mode = Mode;
        var m = TimePattern.Match(Time.Trim());
        if (!m.Success)
        {
            Error = L.Get("ErrTimerTime");
            return null;
        }
        var negative = m.Groups[1].Value == "-";
        var hours = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        var minutes = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        // Tasmota accepts 00:00–23:59, and offsets of at most 11:59 from sunrise / sunset.
        if (minutes > 59 || (mode == 0 ? negative || hours > 23 : hours > 11))
        {
            Error = L.Get("ErrTimerTime");
            return null;
        }
        if (!int.TryParse(Window.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var window) || window > 15)
        {
            Error = L.Get("ErrTimerWindow");
            return null;
        }

        var days = new char[7];
        foreach (var d in DayOptions) days[d.Value] = d.IsSelected ? '1' : '0';

        var t = _timer.Clone();
        t.Enable = Enabled ? 1 : 0;
        t.Repeat = Repeat ? 1 : 0;
        t.Mode = mode;
        t.Time = $"{(negative ? "-" : "")}{hours:00}:{minutes:00}";
        t.Window = window;
        t.Days = new string(days);
        t.Action = ActionOptions.First(o => o.IsSelected).Value;
        t.Output = OutputOptions.First(o => o.IsSelected).Value;
        Error = null;
        return t;
    }
}
