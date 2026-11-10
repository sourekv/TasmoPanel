using System.Windows;
using TasmoPanel.Models;
using TasmoPanel.ViewModels;

namespace TasmoPanel.Views;

public partial class TimerDialog : Window
{
    private readonly TimerEditViewModel _vm;

    public TimerDialog(TimerEditViewModel vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        Loaded += (_, _) => { TimeBox.Focus(); TimeBox.SelectAll(); };
    }

    /// <summary>The validated timer after the dialog was confirmed.</summary>
    public TasmotaTimer? Result { get; private set; }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        Result = _vm.Build();
        if (Result != null) DialogResult = true;
    }
}
