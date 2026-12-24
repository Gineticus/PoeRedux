using CommunityToolkit.Mvvm.ComponentModel;
using PoeRedux.Patches;

namespace PoeRedux.ViewModels;

public enum UniqueFilter
{
    All,
    Selected,
    Unselected,
}

public sealed partial class UniqueItemsViewModel : SettingsViewModel
{
    private readonly UniqueItems _items;
    private readonly IconCatalog _icons;
    private string? _path;
    private int _version;

    public UniqueItemsViewModel(UniqueItems items, IconCatalog icons) : base(items)
    {
        _items = items;
        _icons = icons;
        _icons.Changed += Reload;
    }

    public override string Summary => $"{(CatalogNote is null ? _rows.Count(row => row.IsOn) : _items.Selected.Count)} selected";

    private UniqueRow[] _rows = [];
    public IReadOnlyList<UniqueFilter> Filters { get; } = Enum.GetValues<UniqueFilter>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Choices))]
    public partial UniqueFilter Filter { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Choices))]
    public partial string ItemSearch { get; set; } = "";
    [ObservableProperty] public partial string? CatalogNote { get; set; } = "Choose the game file to load items.";

    public IEnumerable<UniqueRow> Choices
    {
        get
        {
            var search = ItemSearch.Trim();
            return _rows.Where(row =>
                (Filter == UniqueFilter.All || row.IsOn == (Filter == UniqueFilter.Selected))
                && row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    private void SelectionChanged()
    {
        if (Filter != UniqueFilter.All)
            OnPropertyChanged(nameof(Choices));
        NotifyChanged();
    }

    public override void Reload()
    {
        foreach (var row in _rows)
            row.Refresh();
        if (Filter != UniqueFilter.All)
            OnPropertyChanged(nameof(Choices));
    }

    public override async Task LoadAsync(string? path)
    {
        var loading = _icons.LoadAsync(path);
        if (path != null && path == _path)
        {
            await loading;
            return;
        }

        int version = ++_version;
        _path = path;
        _rows = [];
        NotifyChanged();
        OnPropertyChanged(nameof(Choices));
        CatalogNote = path == null ? "Choose the game file to load items." : "Reading unique items…";
        await loading;
        if (path == null || version != _version)
            return;
        try
        {
            var choices = await Task.Run(() => _items.ReadCatalog(path));
            if (version != _version)
                return;
            _rows = choices.Select(c => new UniqueRow(c, _items, _icons, SelectionChanged, NotifyChanged)).ToArray();
            CatalogNote = null;
            NotifyChanged();
            OnPropertyChanged(nameof(Choices));
        }
        catch (Exception e)
        {
            if (version != _version)
                return;
            _path = null;
            CatalogNote = "Cannot read unique items: " + e.Message;
        }
    }
}

public sealed class UniqueRow(UniqueChoice choice, UniqueItems patch, IconCatalog icons,
    Action selectionChanged, Action iconChanged) : ObservableObject, IIconRow
{
    public string Name => choice.Name;
    internal void Refresh()
    {
        OnPropertyChanged(nameof(IsOn));
        _icon?.Refresh();
    }

    private IconPickerViewModel? _icon;
    public IconPickerViewModel Icon => _icon ??= new IconPickerViewModel(
        icons, "Icon for " + choice.Name, () => patch.IconOf(choice.Name),
        icon => { patch.SetIcon(choice.Name, icon); iconChanged(); });

    public bool IsOn
    {
        get => patch.Selected.Contains(choice.Name);
        set
        {
            if (value == IsOn)
                return;
            if (value) patch.Selected.Add(choice.Name);
            else patch.Selected.Remove(choice.Name);
            OnPropertyChanged();
            selectionChanged();
        }
    }
}
