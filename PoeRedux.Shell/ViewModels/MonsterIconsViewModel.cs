using CommunityToolkit.Mvvm.ComponentModel;
using PoeRedux.Patches;

namespace PoeRedux.ViewModels;

/// <summary>A heading of Monster Icons and the switches under it.</summary>
public sealed partial class IconSectionViewModel(string title, IReadOnlyList<SwitchItemViewModel> switches) : ObservableObject
{
    public string Title { get; } = title.ToUpperInvariant();
    public IReadOnlyList<SwitchItemViewModel> Switches { get; } = switches;

    /// <summary>How many of the heading's switches are on.</summary>
    public string Count => $"{Switches.Count(s => s.IsOn)}/{Switches.Count}";

    public void Refresh() => OnPropertyChanged(nameof(Count));
}

public sealed class MonsterIconsViewModel : SettingsViewModel
{
    private readonly IconCatalog _icons;

    public MonsterIconsViewModel(MonsterIcons patch, IconCatalog icons) : base(patch)
    {
        _icons = icons;
        _icons.Changed += RefreshIcons;
        Switches = patch.Switches.Select(s => new SwitchItemViewModel(s, patch, SwitchChanged)
        {
            Icon = patch.IconOf(s.Id) is null ? null : new IconPickerViewModel(icons, "Icon for " + s.Name.ToLowerInvariant(),
                () => patch.IconOf(s.Id) ?? "", icon => { patch.SetIcon(s.Id, icon); NotifyChanged(); }),
        }).ToList();
        Sections = Switches
            .GroupBy(s => patch.SectionOf(s.Id))
            .OrderBy(g => g.Key == MonsterIcons.BeastsSection)
            .Select(g => new IconSectionViewModel(g.Key, g.ToList()))
            .ToList();
    }

    public IReadOnlyList<SwitchItemViewModel> Switches { get; }

    /// <summary>The switches under their headings: monsters first and open, then each kind of object.</summary>
    public IReadOnlyList<IconSectionViewModel> Sections { get; }

    private void SwitchChanged()
    {
        foreach (var section in Sections)
            section.Refresh();
        NotifyChanged();
    }

    public override string Summary => $"{Switches.Count(s => s.IsOn)} of {Switches.Count}";
    public override Task LoadAsync(string? path) => _icons.LoadAsync(path);

    private void RefreshIcons()
    {
        foreach (var item in Switches)
            item.Icon?.Refresh();
    }

    public override void Reload()
    {
        foreach (var item in Switches)
            item.Refresh();
        foreach (var section in Sections)
            section.Refresh();
    }
}
