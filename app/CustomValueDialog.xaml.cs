using System.Windows;
using System.Windows.Input;

namespace SamsungDex.Control;

public partial class CustomValueDialog : Window
{
    private readonly bool _hasSecondValue;
    private readonly int _minimum;
    private readonly int _maximum;

    public int FirstValue { get; private set; }
    public int SecondValue { get; private set; }

    public CustomValueDialog(
        string title,
        string description,
        string firstLabel,
        int firstValue,
        int minimum,
        int maximum,
        string? secondLabel = null,
        int secondValue = 0)
    {
        InitializeComponent();
        Title = title;
        DialogHeading.Text = title;
        DialogDescription.Text = description;
        FirstFieldLabel.Text = firstLabel;
        FirstValueBox.Text = firstValue.ToString();
        _hasSecondValue = secondLabel is not null;
        _minimum = minimum;
        _maximum = maximum;

        if (_hasSecondValue)
        {
            SecondFieldLabel.Text = secondLabel!;
            SecondValueBox.Text = secondValue.ToString();
        }
        else
        {
            SecondField.Visibility = Visibility.Collapsed;
            FieldsGrid.ColumnDefinitions[1].Width = new GridLength(0);
            FirstValueBox.Focus();
        }

        Loaded += (_, _) =>
        {
            FirstValueBox.Focus();
            FirstValueBox.SelectAll();
        };
        PreviewKeyDown += Dialog_PreviewKeyDown;
    }

    private void Dialog_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Save_Click(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(FirstValueBox.Text, out var first) || first < _minimum || first > _maximum)
        {
            ValidationMessage.Text = $"Enter a whole number from {_minimum:N0} to {_maximum:N0}.";
            FirstValueBox.Focus();
            FirstValueBox.SelectAll();
            return;
        }

        var second = 0;
        if (_hasSecondValue && (!int.TryParse(SecondValueBox.Text, out second) || second < _minimum || second > _maximum))
        {
            ValidationMessage.Text = $"Enter a whole number from {_minimum:N0} to {_maximum:N0}.";
            SecondValueBox.Focus();
            SecondValueBox.SelectAll();
            return;
        }

        FirstValue = first;
        SecondValue = second;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void DialogHeader_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
