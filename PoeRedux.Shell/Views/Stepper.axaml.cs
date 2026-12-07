using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using System.Globalization;

namespace PoeRedux.Views;

/// <summary>A number with minus and plus buttons; the mouse wheel and the arrow keys step it too.</summary>
public partial class Stepper : UserControl
{
    public static readonly StyledProperty<double> ValueProperty =
        AvaloniaProperty.Register<Stepper, double>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<double> MinimumProperty = AvaloniaProperty.Register<Stepper, double>(nameof(Minimum));
    public static readonly StyledProperty<double> MaximumProperty = AvaloniaProperty.Register<Stepper, double>(nameof(Maximum), 100);
    public static readonly StyledProperty<double> StepProperty = AvaloniaProperty.Register<Stepper, double>(nameof(Step), 1);
    public static readonly StyledProperty<string> FormatProperty = AvaloniaProperty.Register<Stepper, string>(nameof(Format), "0");

    public Stepper()
    {
        InitializeComponent();
        Focusable = true;
        Down.Click += (_, _) => Move(-1);
        Up.Click += (_, _) => Move(1);
        PointerWheelChanged += (_, e) =>
        {
            Move(e.Delta.Y > 0 ? 1 : -1);
            e.Handled = true;
        };
        KeyDown += (_, e) =>
        {
            if (e.Key is Key.Up or Key.Right) { Move(1); e.Handled = true; }
            else if (e.Key is Key.Down or Key.Left) { Move(-1); e.Handled = true; }
        };
        Show();
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public double Minimum { get => GetValue(MinimumProperty); set => SetValue(MinimumProperty, value); }
    public double Maximum { get => GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public double Step { get => GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public string Format { get => GetValue(FormatProperty); set => SetValue(FormatProperty, value); }

    private void Move(int direction)
    {
        var next = Math.Round((Value + direction * Step) / Step) * Step;
        Value = Math.Round(Math.Clamp(next, Minimum, Maximum), 6);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty || change.Property == FormatProperty
            || change.Property == MinimumProperty || change.Property == MaximumProperty)
            Show();
    }

    private void Show()
    {
        if (ValueText is null)
            return;
        ValueText.Text = Value.ToString(Format, CultureInfo.InvariantCulture);
        Down.IsEnabled = Value > Minimum;
        Up.IsEnabled = Value < Maximum;
    }
}
