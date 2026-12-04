using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoeRedux.Data;
using PoeRedux.Patches;
using System.Runtime.InteropServices;

namespace PoeRedux.ViewModels;

/// <summary>One minimap icon of the game, with its picture from the game's icon sheet.</summary>
public sealed class IconViewModel(string name, Bitmap? picture, bool isEmpty)
{
    public string Name { get; } = name;
    public Bitmap? Picture { get; } = picture;
    public bool HasPicture => Picture is not null;

    /// <summary>The sheet cell is fully transparent: an unused row, left out of the picker.</summary>
    public bool IsEmpty { get; } = isEmpty;
}

/// <summary>An icon in the picker of one switch.</summary>
public sealed class IconCellViewModel(IconViewModel icon, bool isSelected)
{
    public IconViewModel Icon { get; } = icon;
    public string Name => Icon.Name;
    public Bitmap? Picture => Icon.Picture;
    public bool HasPicture => Icon.HasPicture;
    public bool IsSelected { get; } = isSelected;
}

/// <summary>The icon a Monster Icons switch shows on the minimap, and the picker for it.</summary>
public sealed partial class IconChoiceViewModel : ObservableObject
{
    private readonly MonsterIconsViewModel _owner;
    private readonly string _switchId;

    public IconChoiceViewModel(MonsterIconsViewModel owner, string switchId, string switchName)
    {
        _owner = owner;
        _switchId = switchId;
        Title = "Icon for " + switchName.ToLowerInvariant();
    }

    public string Title { get; }
    public string Name => _owner.Patch.IconOf(_switchId) ?? "";
    public Bitmap? Picture => _owner.Find(Name)?.Picture;
    public bool HasPicture => Picture is not null;

    private string DefaultName => MonsterIcons.DefaultIconOf(_switchId) ?? "";
    public string DefaultLabel => $"Use default ({DefaultName})";
    public bool IsDefault => Name == DefaultName;

    /// <summary>Loading, a missing game file or a read error, as the picker shows it.</summary>
    public string? Note => _owner.IconsNote;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Matches), nameof(HasNoMatches))]
    public partial string Search { get; set; } = "";

    public IReadOnlyList<IconCellViewModel> Matches
    {
        get
        {
            var name = Name;
            var search = Search.Trim();
            return _owner.Icons
                .Where(i => (!i.IsEmpty || i.Name == name) && (search.Length == 0 || i.Name.Contains(search, StringComparison.OrdinalIgnoreCase)))
                .Select(i => new IconCellViewModel(i, i.Name == name))
                .ToList();
        }
    }

    public bool HasNoMatches => _owner.Icons.Count > 0 && Matches.Count == 0;

    [RelayCommand]
    private void Pick(IconCellViewModel cell)
    {
        _owner.Patch.SetIcon(_switchId, cell.Name);
        Refresh();
        _owner.IconChanged();
    }

    [RelayCommand]
    private void UseDefault()
    {
        _owner.Patch.SetIcon(_switchId, DefaultName);
        Refresh();
        _owner.IconChanged();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Picture));
        OnPropertyChanged(nameof(HasPicture));
        OnPropertyChanged(nameof(IsDefault));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(Matches));
        OnPropertyChanged(nameof(HasNoMatches));
    }
}

/// <summary>A heading of Monster Icons and the switches under it; every heading but the monsters' starts folded.</summary>
public sealed partial class IconSectionViewModel(string title, IReadOnlyList<SwitchItemViewModel> switches, bool isOpen) : ObservableObject
{
    public string Title { get; } = title;
    public IReadOnlyList<SwitchItemViewModel> Switches { get; } = switches;

    /// <summary>The monsters' heading is a plain list; the others fold.</summary>
    public bool IsFoldable { get; } = !isOpen;

    [ObservableProperty] public partial bool IsOpen { get; set; } = isOpen;

    /// <summary>How many of the heading's switches are on, shown next to a folded heading.</summary>
    public string Count => $"{Switches.Count(s => s.IsOn)} of {Switches.Count}";

    public void Refresh() => OnPropertyChanged(nameof(Count));
}

/// <summary>Monster Icons: its switches, and an icon picker for the switches that show an icon.</summary>
public sealed partial class MonsterIconsViewModel : SettingsViewModel
{
    private readonly Func<string?> _gamePath;
    private Dictionary<string, IconViewModel> _byName = new(StringComparer.Ordinal);
    private string? _loadedFor;

    public MonsterIconsViewModel(MonsterIcons patch, Func<string?> gamePath) : base(patch)
    {
        Patch = patch;
        _gamePath = gamePath;
        Switches = patch.Switches.Select(s => new SwitchItemViewModel(s, patch, SwitchChanged)
        {
            Icon = patch.IconOf(s.Id) is null ? null : new IconChoiceViewModel(this, s.Id, s.Name),
        }).ToList();
        Sections = Switches
            .GroupBy(s => patch.SectionOf(s.Id))
            .Select(g => new IconSectionViewModel(g.Key, g.ToList(), isOpen: g.Key == MonsterIcons.MonstersSection))
            .ToList();
    }

    public new MonsterIcons Patch { get; }
    public string Header => Patch.SwitchHeader;
    public IReadOnlyList<SwitchItemViewModel> Switches { get; }

    /// <summary>The switches under their headings: monsters first and open, then each kind of object.</summary>
    public IReadOnlyList<IconSectionViewModel> Sections { get; }

    private void SwitchChanged()
    {
        foreach (var section in Sections)
            section.Refresh();
        NotifyChanged();
    }
    public override string Summary => $"{Patch.OnSwitches.Count()} of {Patch.Switches.Count}";

    /// <summary>Every icon of the game file, empty until <see cref="LoadIconsAsync"/> has read them.</summary>
    public IReadOnlyList<IconViewModel> Icons { get; private set; } = [];

    private bool _loadingIcons;
    [ObservableProperty] public partial string? IconsNote { get; set; } = "Choose the game file to see the icons.";

    internal IconViewModel? Find(string name) => _byName.GetValueOrDefault(name);

    internal void IconChanged() => NotifyChanged();

    public override void Reload()
    {
        foreach (var s in Switches)
            s.Refresh();
        foreach (var section in Sections)
            section.Refresh();
    }

    /// <summary>Reads the icons and their pictures from the selected game file, once per file.</summary>
    public async Task LoadIconsAsync()
    {
        var path = _gamePath();
        if (path is null)
        {
            IconsNote = "Choose the game file to see the icons.";
            RefreshChoices();
            return;
        }
        if (path == _loadedFor || _loadingIcons)
            return;

        _loadingIcons = true;
        IconsNote = "Reading icons from the game file…";
        RefreshChoices();
        try
        {
            var game = Patch.Game;
            var (pictures, problem) = await Task.Run(() => MinimapIconPictures.Read(path, game));
            var icons = pictures.Select(p => new IconViewModel(p.Name, ToBitmap(p.Rgba), p.Rgba is { } px && IsTransparent(px))).ToList();
            Icons = icons;
            _byName = icons.GroupBy(i => i.Name, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            _loadedFor = path;
            IconsNote = problem is null ? null : "Could not read the icon pictures, so the list shows names: " + problem;
        }
        catch (Exception e)
        {
            IconsNote = "Could not read the icons: " + e.Message;
        }
        finally
        {
            _loadingIcons = false;
            RefreshChoices();
        }
    }

    private void RefreshChoices()
    {
        foreach (var s in Switches)
            s.Icon?.Refresh();
    }

    private static bool IsTransparent(byte[] rgba)
    {
        for (var i = 3; i < rgba.Length; i += 4)
        {
            if (rgba[i] != 0)
                return false;
        }
        return true;
    }

    private static Bitmap? ToBitmap(byte[]? rgba)
    {
        if (rgba is null)
            return null;
        const int size = MinimapIconSheet.CellSize;
        var bitmap = new WriteableBitmap(new PixelSize(size, size), new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Unpremul);
        using var buffer = bitmap.Lock();
        for (var row = 0; row < size; row++)
            Marshal.Copy(rgba, row * size * 4, buffer.Address + row * buffer.RowBytes, size * 4);
        return bitmap;
    }
}
