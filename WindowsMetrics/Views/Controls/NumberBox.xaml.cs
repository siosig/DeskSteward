using System.Globalization;
using System.Windows;
using System.Windows.Input;
// Both WPF and WinForms are referenced.
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace WindowsMetrics.Views.Controls;

/// <summary>A numeric input with a range and arrow-key steps.</summary>
public partial class NumberBox : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(NumberBox),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnDisplayChanged));

    public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register(
        nameof(Minimum), typeof(double), typeof(NumberBox), new PropertyMetadata(double.MinValue));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(NumberBox), new PropertyMetadata(double.MaxValue));

    public static readonly DependencyProperty IncrementProperty = DependencyProperty.Register(
        nameof(Increment), typeof(double), typeof(NumberBox), new PropertyMetadata(1.0));

    public static readonly DependencyProperty DecimalPlacesProperty = DependencyProperty.Register(
        nameof(DecimalPlaces), typeof(int), typeof(NumberBox), new PropertyMetadata(0, OnDisplayChanged));

    public NumberBox()
    {
        InitializeComponent();
        UpdateText();
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public double Increment
    {
        get => (double)GetValue(IncrementProperty);
        set => SetValue(IncrementProperty, value);
    }

    public int DecimalPlaces
    {
        get => (int)GetValue(DecimalPlacesProperty);
        set => SetValue(DecimalPlacesProperty, value);
    }

    private static void OnDisplayChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((NumberBox)d).UpdateText();

    private string Format(double value) =>
        value.ToString("F" + DecimalPlaces.ToString(CultureInfo.InvariantCulture), CultureInfo.CurrentCulture);

    private void UpdateText() => Input.Text = Format(Value);

    private void SetRounded(double value) => SetCurrentValue(
        ValueProperty, Math.Round(Math.Clamp(value, Minimum, Maximum), DecimalPlaces));

    private void Commit()
    {
        // Untouched text must not replace the value with its rounded display.
        if (Input.Text != Format(Value)
            && double.TryParse(Input.Text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out double parsed)
            && double.IsFinite(parsed))
        {
            SetRounded(parsed);
        }
        UpdateText();
    }

    private void Input_LostFocus(object sender, RoutedEventArgs e) => Commit();

    private void Input_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            // Left unhandled so the default button still receives it.
            Commit();
        }
        else if (e.Key is Key.Up or Key.Down)
        {
            Commit();
            SetRounded(Value + (e.Key == Key.Up ? Increment : -Increment));
            e.Handled = true;
        }
    }
}
