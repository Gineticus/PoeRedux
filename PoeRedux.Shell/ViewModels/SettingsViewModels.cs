using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoeRedux.Patches;
using PoeRedux.Patches.ModColors;
using System.Collections.ObjectModel;
using System.Globalization;

namespace PoeRedux.ViewModels;

/// <summary>The right-hand panel of a patch: its settings, or only its description when it has none.</summary>
public abstract partial class SettingsViewModel : ObservableObject
{
    protected SettingsViewModel(IPatch patch) => Patch = patch;

    public IPatch Patch { get; }
    public string Name => Patch.Name;
    public string Description => Patch.Description;

    public virtual string Summary => "";
    public virtual bool CanReset => Patch is IPatchSettings;

    /// <summary>Raised when a setting changes, so the row summary and the saved settings follow.</summary>
    public event EventHandler? Changed;

    protected void NotifyChanged()
    {
        OnPropertyChanged(nameof(Summary));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Reset()
    {
        if (Patch is IPatchSettings settings)
            settings.ResetSettings();
        Reload();
        NotifyChanged();
    }

    /// <summary>Reads every value back from the patch after it changed outside this view model.</summary>
    public abstract void Reload();

    /// <summary>Loads game data when the panel opens or the game file changes.</summary>
    public virtual Task LoadAsync(string? path) => Task.CompletedTask;

    public static SettingsViewModel For(IPatch patch, IconCatalog catalog) => patch switch
    {
        ColorMods colorMods => new ColorModsViewModel(colorMods),
        Camera camera => new CameraViewModel(camera),
        AtlasFog fog => new AtlasFogViewModel(fog),
        Minimap minimap => new MinimapViewModel(minimap),
        MonsterIcons icons => new MonsterIconsViewModel(icons, catalog),
        UniqueItems items => new UniqueItemsViewModel(items, catalog),
        SwitchPatch switches => new SwitchesViewModel(switches),
        FolderSweepPatch folders => new FoldersViewModel(folders),
        _ => new InfoViewModel(patch),
    };
}

/// <summary>A patch without settings: only its notes show.</summary>
public sealed class InfoViewModel(IPatch patch) : SettingsViewModel(patch)
{
    public override void Reload() { }
}

public sealed class AtlasFogViewModel(AtlasFog fog) : SettingsViewModel(fog)
{
    public override string Summary => $"{fog.OpacityPercent}%";

    public double OpacityPercent
    {
        get => fog.OpacityPercent;
        set
        {
            if (!double.IsFinite(value)) return;
            int percent = (int)Math.Round(Math.Clamp(value, 0, 100));
            if (percent == fog.OpacityPercent) return;
            fog.OpacityPercent = percent;
            Reload();
            NotifyChanged();
        }
    }

    public override void Reload() => OnPropertyChanged(nameof(OpacityPercent));
}

public sealed partial class CameraViewModel : SettingsViewModel
{
    private readonly Camera _camera;

    public CameraViewModel(Camera camera) : base(camera)
    {
        _camera = camera;
        Zoom = camera.ZoomLevel;
    }

    public double Min => Camera.MinZoom;
    public double Max => Camera.MaxZoom;
    public override string Summary => $"zoom {_camera.ZoomLevel.ToString("0.0", CultureInfo.InvariantCulture)}";

    [ObservableProperty]
    public partial double Zoom { get; set; }

    /// <summary>Quick picks under the stepper.</summary>
    public IReadOnlyList<ZoomPresetViewModel> Presets =>
        [.. new[] { 1.2, 1.5, 1.8, 2.1, 2.4 }.Select((v, i) => new ZoomPresetViewModel(i, v, Math.Abs(v - Zoom) < 0.001, () => Zoom = v))];

    partial void OnZoomChanged(double value)
    {
        _camera.ZoomLevel = value;
        OnPropertyChanged(nameof(Presets));
        NotifyChanged();
    }

    public override void Reload() => Zoom = _camera.ZoomLevel;
}

/// <summary>One quick zoom pick: its value, whether it is the current zoom, and the command that sets it.</summary>
public sealed partial class ZoomPresetViewModel(int index, double value, bool isCurrent, Action pick)
{
    /// <summary>The column the pick stands in.</summary>
    public int Index { get; } = index;
    public string Text { get; } = value.ToString("0.0", CultureInfo.InvariantCulture);
    public bool IsCurrent { get; } = isCurrent;

    [RelayCommand]
    private void Pick() => pick();
}

public sealed partial class MinimapViewModel : SettingsViewModel
{
    private readonly Minimap _minimap;
    private bool _loading;

    public MinimapViewModel(Minimap minimap) : base(minimap)
    {
        _minimap = minimap;
        Reload();
    }

    public override string Summary => _minimap.IsDefault ? "Default" : "Custom";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoundaryBrush))]
    public partial Color BoundaryColor { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(BoundaryBrush))]
    public partial double BoundaryOpacityPercent { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(WalkableBrush))]
    public partial Color WalkableColor { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(WalkableBrush))]
    public partial double WalkableOpacityPercent { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EdgeBrush))]
    public partial Color EdgeColor { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(EdgeBrush))]
    public partial double EdgeOpacityPercent { get; set; }

    public IBrush WalkableBrush => new SolidColorBrush(WalkableColor, WalkableOpacityPercent / 100);
    public IBrush EdgeBrush => EdgeShade(EdgeColor, EdgeOpacityPercent / 100);

    // Like the game: each channel times EdgeGain and opacity, capped at 1, so colors wash out past ~10%.
    private static SolidColorBrush EdgeShade(Color color, double opacity)
    {
        double Light(byte value) => Math.Min(1, value / 255.0 * Minimap.EdgeGain * opacity);
        double r = Light(color.R), g = Light(color.G), b = Light(color.B);
        var peak = Math.Max(r, Math.Max(g, b));
        if (peak <= 0)
            return new SolidColorBrush(Colors.Transparent);
        byte Hue(double value) => (byte)Math.Round(value / peak * 255);
        return new SolidColorBrush(Color.FromRgb(Hue(r), Hue(g), Hue(b)), peak);
    }

    public IBrush BoundaryBrush => new SolidColorBrush(BoundaryColor, BoundaryOpacityPercent / 100);

    partial void OnBoundaryColorChanged(Color value) => Push();
    partial void OnBoundaryOpacityPercentChanged(double value) => Push();
    partial void OnWalkableColorChanged(Color value) => Push();
    partial void OnWalkableOpacityPercentChanged(double value) => Push();
    partial void OnEdgeColorChanged(Color value) => Push();
    partial void OnEdgeOpacityPercentChanged(double value) => Push();

    private void Push()
    {
        if (_loading)
            return;
        _minimap.BoundaryColor = new Rgb(BoundaryColor.R, BoundaryColor.G, BoundaryColor.B);
        _minimap.BoundaryOpacity = Math.Round(BoundaryOpacityPercent) / 100;
        _minimap.WalkableColor = new Rgb(WalkableColor.R, WalkableColor.G, WalkableColor.B);
        _minimap.WalkableOpacity = Math.Round(WalkableOpacityPercent) / 100;
        _minimap.EdgeColor = new Rgb(EdgeColor.R, EdgeColor.G, EdgeColor.B);
        _minimap.EdgeOpacity = Math.Round(EdgeOpacityPercent) / 100;
        NotifyChanged();
    }

    public override void Reload()
    {
        _loading = true;
        BoundaryColor = Color.FromRgb(_minimap.BoundaryColor.R, _minimap.BoundaryColor.G, _minimap.BoundaryColor.B);
        BoundaryOpacityPercent = Math.Round(_minimap.BoundaryOpacity * 100);
        WalkableColor = Color.FromRgb(_minimap.WalkableColor.R, _minimap.WalkableColor.G, _minimap.WalkableColor.B);
        WalkableOpacityPercent = Math.Round(_minimap.WalkableOpacity * 100);
        EdgeColor = Color.FromRgb(_minimap.EdgeColor.R, _minimap.EdgeColor.G, _minimap.EdgeColor.B);
        EdgeOpacityPercent = Math.Round(_minimap.EdgeOpacity * 100);
        _loading = false;
    }
}

/// <param name="changed">Called after the switch was turned on or off.</param>
public sealed partial class SwitchItemViewModel(PatchSwitch patchSwitch, SwitchPatch patch, Action changed) : ObservableObject, IIconRow
{
    public string Name => patchSwitch.Name;
    public string Id => patchSwitch.Id;

    public bool IsOn
    {
        get => !patch.Off.Contains(patchSwitch.Id);
        set
        {
            if (value == IsOn)
                return;
            if (value) patch.Off.Remove(patchSwitch.Id);
            else patch.Off.Add(patchSwitch.Id);
            OnPropertyChanged();
            changed();
        }
    }

    /// <summary>The icon this switch shows, for Monster Icons; null for switches without one.</summary>
    public IconPickerViewModel? Icon { get; init; }

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsOn));
        Icon?.Refresh();
    }
}

public sealed class SwitchesViewModel : SettingsViewModel
{
    public SwitchesViewModel(SwitchPatch patch) : base(patch)
    {
        Patch = patch;
        Switches = patch.Switches.Select(s => new SwitchItemViewModel(s, patch, NotifyChanged)).ToList();
    }

    public new SwitchPatch Patch { get; }
    /// <summary>Set in capitals, as section headings are.</summary>
    public string Header => Patch.SwitchHeader.ToUpperInvariant();
    public IReadOnlyList<SwitchItemViewModel> Switches { get; }
    public override string Summary => $"{Patch.OnSwitches.Count()} of {Patch.Switches.Count}";

    public override void Reload()
    {
        foreach (var s in Switches)
            s.Refresh();
    }
}

public sealed partial class FoldersViewModel : SettingsViewModel
{
    public FoldersViewModel(FolderSweepPatch patch) : base(patch)
    {
        Patch = patch;
        Reload();
    }

    public new FolderSweepPatch Patch { get; }
    public ObservableCollection<string> Kept { get; } = [];
    public string Root => Patch.Root + "/";
    public override string Summary => $"{Patch.Kept.Count} kept";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    public partial string NewFolder { get; set; } = "";

    private bool CanAdd() => NewFolder.Trim().TrimEnd('/') is var f && f.StartsWith(Root, StringComparison.Ordinal) && f.Length > Root.Length && !Patch.Kept.Contains(f);

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        Patch.Kept.Add(NewFolder.Trim().TrimEnd('/'));
        NewFolder = "";
        Reload();
        NotifyChanged();
    }

    [RelayCommand]
    private void Remove(string folder)
    {
        Patch.Kept.Remove(folder);
        Reload();
        NotifyChanged();
    }

    public override void Reload()
    {
        Kept.Clear();
        foreach (var folder in Patch.Kept)
            Kept.Add(folder);
    }
}
