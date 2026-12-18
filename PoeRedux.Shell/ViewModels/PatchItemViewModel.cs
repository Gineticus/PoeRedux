using CommunityToolkit.Mvvm.ComponentModel;
using PoeRedux.Patches;

namespace PoeRedux.ViewModels;

/// <summary>One row of the patch list.</summary>
public partial class PatchItemViewModel : ObservableObject
{
    public PatchItemViewModel(IPatch patch, SettingsViewModel settings)
    {
        Patch = patch;
        Notes = PatchNotes.For(patch.Id);
        Settings = settings;
        settings.Changed += (_, _) => OnPropertyChanged(nameof(Summary));
    }

    public IPatch Patch { get; }
    public SettingsViewModel Settings { get; }
    public string Id => Patch.Id;
    public string Name => Patch.Name;
    public string Description => Patch.Description;

    /// <summary>What the patch changes in the game files, shown above its settings.</summary>
    public string Notes { get; }

    /// <summary>Short state shown at the end of the row, such as "zoom 2.4".</summary>
    public string Summary => Settings.Summary;

    /// <summary>Whether Apply uses this patch.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>Whether this row's settings are shown.</summary>
    [ObservableProperty]
    public partial bool IsCurrent { get; set; }
}

/// <summary>One column of tiles: a category, how many of its patches are on, and a switch for all of them.</summary>
public sealed partial class PatchGroupViewModel : ObservableObject
{
    public PatchGroupViewModel(string title, IReadOnlyList<PatchItemViewModel> items)
    {
        Title = title;
        Items = items;
        foreach (var item in items)
            item.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(PatchItemViewModel.IsSelected))
                {
                    OnPropertyChanged(nameof(Count));
                    OnPropertyChanged(nameof(AllLabel));
                }
            };
    }

    /// <summary>Set in capitals, as section headings are.</summary>
    public string Title { get; }

    public IReadOnlyList<PatchItemViewModel> Items { get; }

    private bool AllOn => Items.All(i => i.IsSelected);

    public string Count => $"{Items.Count(i => i.IsSelected)}/{Items.Count}";

    public string AllLabel => AllOn ? "All off" : "All on";

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    private void ToggleAll()
    {
        var on = !AllOn;
        foreach (var item in Items)
            item.IsSelected = on;
    }

    /// <summary>The column a patch's tile stands in.</summary>
    // The three columns, by what a patch is for, in the order the tiles appear: see more, clear the world,
    // clear effects. A patch missing here (a new one) goes to the end of the last column.
    private static readonly string[][] Columns =
    [
        ["camera", "minimap", "color-mods", "monster-icons", "unique-items", "atlas-fog", "monster-hp"],
        ["environment", "light", "shadow", "post-process", "delirium", "corpse"],
        ["particles", "effects", "mtx", "loading-screen", "black-screen"],
    ];

    public static int ColumnOf(IPatch patch) =>
        Array.FindIndex(Columns, c => c.Contains(patch.Id)) is var i and >= 0 ? i : Columns.Length - 1;

    /// <summary>A patch's place inside its column.</summary>
    public static int OrderOf(IPatch patch) =>
        Array.IndexOf(Columns[ColumnOf(patch)], patch.Id) is var i and >= 0 ? i : int.MaxValue;

    public static string TitleOf(int column) => column switch
    {
        0 => "INFO",
        1 => "SCENE",
        _ => "EFFECTS",
    };
}
