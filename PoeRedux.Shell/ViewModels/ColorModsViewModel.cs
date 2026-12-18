using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using PoeRedux.Models;
using PoeRedux.Patches;
using PoeRedux.Patches.ModColors;
using System.Collections.ObjectModel;

namespace PoeRedux.ViewModels;

public sealed partial class ModGroupViewModel : ObservableObject
{
    private readonly ModColorGroup _group;
    private readonly Action _changed;

    public ModGroupViewModel(ModColorGroup group, Action changed)
    {
        _group = group;
        _changed = changed;
        Color = ToColor(group.Color);
    }

    public string Id => _group.Id;
    public string Name => _group.Id;

    [ObservableProperty]
    public partial Color Color { get; set; }

    [ObservableProperty]
    public partial int Count { get; set; }

    public IBrush Brush => new SolidColorBrush(Color);

    partial void OnColorChanged(Color value)
    {
        _group.Color = new Rgb(value.R, value.G, value.B);
        OnPropertyChanged(nameof(Brush));
        _changed();
    }

    public void Reload() => Color = ToColor(_group.Color);

    private static Color ToColor(Rgb rgb) => Color.FromRgb(rgb.R, rgb.G, rgb.B);
}

public sealed partial class ModLineViewModel : ObservableObject
{
    private static readonly IBrush ModBlue = new SolidColorBrush(Color.Parse("#8888FF"));
    private readonly ColorModsViewModel _owner;

    public ModLineViewModel(ModLine line, ColorModsViewModel owner)
    {
        Line = line;
        _owner = owner;
    }

    public ModLine Line { get; }
    public string Key => Line.Key;
    public string Text => Line.Text;
    public string Category => Line.Category;

    private ModLineChoice Choice => _owner.Patch.ChoiceFor(Line.Key);

    public bool IsOn
    {
        get => Choice.Enabled;
        set
        {
            if (value == IsOn)
                return;
            _owner.Patch.Choices[Line.Key] = Choice with { Enabled = value };
            Refresh();
            _owner.LineChanged();
        }
    }

    public ModGroupViewModel Group
    {
        get => _owner.Groups.First(g => g.Id == Choice.Group);
        set
        {
            if (value is null || value.Id == Choice.Group)
                return;
            _owner.Patch.Choices[Line.Key] = new ModLineChoice(true, value.Id);
            Refresh();
            _owner.LineChanged();
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SetGroup(ModGroupViewModel group) => Group = group;

    /// <summary>The color the game will print this line in after Apply.</summary>
    public IBrush Brush => IsOn ? Group.Brush : ModBlue;


    public IReadOnlyList<ModGroupViewModel> Groups => _owner.Groups;

    public void Refresh()
    {
        OnPropertyChanged(nameof(IsOn));
        OnPropertyChanged(nameof(Group));
        OnPropertyChanged(nameof(Brush));
    }
}

public sealed class ModCategoryViewModel(string title, IReadOnlyList<ModLineViewModel> lines)
{
    /// <summary>Set in capitals, as section headings are.</summary>
    public string Title { get; } = title.ToUpperInvariant();
    public IReadOnlyList<ModLineViewModel> Lines { get; } = lines;
}

public enum LineFilter
{
    All,
    Colored,
    NotColored,
}

public sealed partial class ColorModsViewModel : SettingsViewModel
{
    private (string Path, DateTime Modified)? _source;
    private int _version;

    public ColorModsViewModel(ColorMods patch) : base(patch)
    {
        Patch = patch;
        Groups = patch.Groups.Select(g => new ModGroupViewModel(g, GroupChanged)).ToList();
        ItemName = patch.Game == PoeGame.PoE2 ? "Waystone (Tier 15)" : "Cemetery Map";
        TierLine = patch.Game == PoeGame.PoE2 ? "Waystone Tier: 15" : "Map Tier: 16";
        Rebuild();
    }

    public new ColorMods Patch { get; }
    public IReadOnlyList<ModLineViewModel> Lines { get; private set; } = [];
    public IReadOnlyList<ModGroupViewModel> Groups { get; }
    public ObservableCollection<ModCategoryViewModel> Categories { get; } = [];
    public ObservableCollection<ModLineViewModel> PreviewLines { get; } = [];

    /// <summary>
    /// The item the preview imitates. PoE 2 names waystones by tier; PoE 1 maps carry an area name, and Cemetery Map is
    /// one of the game's map bases.
    /// </summary>
    public string ItemName { get; }

    public string TierLine { get; }

    public int ColoredLines => Lines.Count == 0 ? Patch.Choices.Values.Count(c => c.Enabled) : Lines.Count(l => l.IsOn);
    public override string Summary => $"{ColoredLines} lines";

    public IReadOnlyList<LineFilter> Filters { get; } = Enum.GetValues<LineFilter>();

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial LineFilter Filter { get; set; }

    [ObservableProperty]
    public partial ModLineViewModel? SelectedLine { get; set; }

    [ObservableProperty]
    public partial bool HasNoMatches { get; set; }

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "Choose the game file to load mods.";

    public override async Task LoadAsync(string? path)
    {
        var source = path is null ? ((string, DateTime)?)null : (path, File.GetLastWriteTimeUtc(path));
        if (source == _source)
            return;

        int version = ++_version;
        _source = source;
        EmptyMessage = path is null ? "Choose the game file to load mods." : "Reading mod lines…";
        SetLines([]);
        if (path is null)
            return;
        try
        {
            var catalog = await Task.Run(() => Patch.ReadCatalog(path));
            if (version != _version)
                return;
            EmptyMessage = "No mod line matches.";
            SetLines(catalog.Select(l => new ModLineViewModel(l, this)).ToArray());
        }
        catch (Exception e)
        {
            if (version != _version)
                return;
            _source = null;
            EmptyMessage = "Cannot read mod lines: " + e.Message;
        }
    }

    private void SetLines(IReadOnlyList<ModLineViewModel> lines)
    {
        Lines = lines;
        SelectedLine = null;
        OnPropertyChanged(nameof(Lines));
        OnPropertyChanged(nameof(ColoredLines));
        Rebuild();
        NotifyChanged();
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void SelectLine(ModLineViewModel line) => SelectedLine = line;

    partial void OnSearchChanged(string value) => Rebuild();
    partial void OnFilterChanged(LineFilter value) => Rebuild();
    partial void OnSelectedLineChanged(ModLineViewModel? value) => RebuildPreview();

    private void GroupChanged()
    {
        // Groups set their color while this view model is still being built.
        if (Groups is null)
            return;
        foreach (var line in Lines)
            line.Refresh();
        RebuildPreview();
        NotifyChanged();
    }

    internal void LineChanged()
    {
        OnPropertyChanged(nameof(ColoredLines));
        RebuildPreview();
        if (Filter != LineFilter.All)
            Rebuild();
        NotifyChanged();
    }

    private void Rebuild()
    {
        var words = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var shown = Lines.Where(l =>
            (Filter == LineFilter.All || l.IsOn == (Filter == LineFilter.Colored))
            && words.All(w => l.Text.Contains(w, StringComparison.OrdinalIgnoreCase) || l.Key.Contains(w, StringComparison.OrdinalIgnoreCase)));
        Categories.Clear();
        foreach (var category in shown.GroupBy(l => l.Category))
            Categories.Add(new ModCategoryViewModel(category.Key, category.ToList()));
        HasNoMatches = Categories.Count == 0;
        RebuildPreview();
    }

    // The tooltip preview: a red (Dangerous) line and a standard, uncolored one. A picked line takes the place of the
    // one like it: a colored pick replaces the red line, an uncolored pick the standard one.
    private void RebuildPreview()
    {
        foreach (var g in Groups)
            g.Count = Lines.Count(l => l.IsOn && l.Group == g);
        var colored = SelectedLine is { IsOn: true } ? SelectedLine
            : Lines.FirstOrDefault(l => l.IsOn && l.Group.Id == ModColorDefaults.Dangerous) ?? Lines.FirstOrDefault(l => l.IsOn);
        var plain = SelectedLine is { IsOn: false } ? SelectedLine : Lines.FirstOrDefault(l => !l.IsOn);
        PreviewLines.Clear();
        foreach (var line in new[] { colored, plain })
            if (line is not null)
                PreviewLines.Add(line);
    }

    public override void Reload()
    {
        foreach (var group in Groups)
            group.Reload();
        foreach (var line in Lines)
            line.Refresh();
        OnPropertyChanged(nameof(ColoredLines));
        Rebuild();
    }
}
