using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace PoeRedux.Views;

/// <summary>A color swatch that opens a <see cref="ColorChooser"/>.</summary>
public partial class ColorField : UserControl
{
    public static readonly StyledProperty<Color> ColorProperty =
        AvaloniaProperty.Register<ColorField, Color>(nameof(Color), Colors.White, defaultBindingMode: BindingMode.TwoWay);

    public ColorField()
    {
        InitializeComponent();
        Chooser.PropertyChanged += (_, e) =>
        {
            if (e.Property == ColorChooser.ColorProperty)
                Color = Chooser.Color;
        };
        Show(Color);
    }

    public Color Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ColorProperty && Chooser is not null)
            Show(change.GetNewValue<Color>());
        else if (change.Property == AutomationProperties.NameProperty && Swatch is not null)
            AutomationProperties.SetName(Swatch, change.GetNewValue<string?>());
    }

    private void Show(Color color)
    {
        SwatchFill.Background = new SolidColorBrush(color);
        if (Chooser.Color != color)
            Chooser.Color = color;
    }
}
