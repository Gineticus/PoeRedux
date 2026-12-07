using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using System.Globalization;

namespace PoeRedux.Views;

/// <summary>A compact color chooser: spectrum, brightness and a hex box.</summary>
public partial class ColorChooser : UserControl
{
    public static readonly StyledProperty<Color> ColorProperty =
        AvaloniaProperty.Register<ColorChooser, Color>(nameof(Color), Colors.White, defaultBindingMode: BindingMode.TwoWay);

    private bool _syncing;

    public ColorChooser()
    {
        InitializeComponent();
        Spectrum.ColorChanged += (_, e) =>
        {
            if (!_syncing)
                Color = e.NewColor;
        };
        Hex.LostFocus += (_, _) => ReadHex();
        Hex.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
                ReadHex();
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
        if (change.Property == ColorProperty && Spectrum is not null)
            Show(change.GetNewValue<Color>());
    }

    private void Show(Color color)
    {
        _syncing = true;
        if (Spectrum.Color != color)
            Spectrum.Color = color;
        Hex.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        _syncing = false;
    }

    /// <summary>Takes the hex box's code when it is a full #RRGGBB; anything else puts the current color back.</summary>
    private void ReadHex()
    {
        var text = (Hex.Text ?? "").Trim().TrimStart('#');
        if (text.Length == 6 && uint.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
            Color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        else
            Show(Color);
    }
}
