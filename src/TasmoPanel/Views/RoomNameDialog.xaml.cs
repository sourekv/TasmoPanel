using System.Windows;

namespace TasmoPanel.Views;

/// <summary>Asks for a room name (add or rename). The validation returns an error text or null.</summary>
public partial class RoomNameDialog : Window
{
    private readonly Func<string, string?> _validate;

    public RoomNameDialog(string title, string initial, Func<string, string?> validate)
    {
        InitializeComponent();
        _validate = validate;
        Title = Heading.Text = title;
        NameBox.Text = initial;
        Loaded += (_, _) => { NameBox.Focus(); NameBox.SelectAll(); };
    }

    public string RoomName => NameBox.Text.Trim();

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        var error = _validate(NameBox.Text);
        if (error != null)
        {
            Error.Text = error;
            Error.Visibility = Visibility.Visible;
            NameBox.Focus();
            return;
        }
        DialogResult = true;
    }
}
