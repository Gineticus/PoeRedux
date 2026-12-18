using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PoeRedux.Data;
using PoeRedux.Models;
using System.Runtime.InteropServices;

namespace PoeRedux.ViewModels;

public interface IIconRow
{
    string Name { get; }
    IconPickerViewModel? Icon { get; }
    bool IsOn { get; set; }
}

/// <summary>One minimap icon of the game, with its picture from the game's icon sheet.</summary>
public sealed record IconViewModel(string Name, Bitmap? Picture, bool IsEmpty, bool IsSelected = false)
{
    public bool HasPicture => Picture is not null;
}

/// <summary>The picker edits a single icon, independently of how the patch stores it.</summary>
public sealed partial class IconPickerViewModel : ObservableObject
{
    private readonly IconCatalog _catalog;
    private readonly Func<string> _read;
    private readonly Action<string> _write;

    public IconPickerViewModel(IconCatalog catalog, string title, Func<string> read, Action<string> write)
    {
        _catalog = catalog;
        _read = read;
        _write = write;
        Title = title;
    }

    public string Title { get; }
    public string Name => _read();
    public Bitmap? Picture => _catalog.Find(Name)?.Picture;
    public bool HasPicture => Picture is not null;

    /// <summary>Loading, a missing game file or a read error, as the picker shows it.</summary>
    public string? Note => _catalog.IconsNote;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Matches), nameof(HasNoMatches))]
    public partial string Search { get; set; } = "";

    private IEnumerable<IconViewModel> FilteredIcons(string name)
    {
        var search = Search.Trim();
        return _catalog.Icons.Where(i => (!i.IsEmpty || i.Name == name)
            && i.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
    }

    // Only the selected cell differs from the shared catalog.
    public IReadOnlyList<IconViewModel> Matches
    {
        get
        {
            var name = Name;
            return FilteredIcons(name).Select(i => i.Name == name ? i with { IsSelected = true } : i).ToList();
        }
    }

    public bool HasNoMatches => _catalog.Icons.Count > 0 && !FilteredIcons(Name).Any();

    [RelayCommand]
    private void Pick(IconViewModel cell)
    {
        _write(cell.Name);
        Refresh();
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Picture));
        OnPropertyChanged(nameof(HasPicture));
        OnPropertyChanged(nameof(Note));
        OnPropertyChanged(nameof(Matches));
        OnPropertyChanged(nameof(HasNoMatches));
    }
}

/// <summary>One icon sheet per game session, shared by every picker in that session.</summary>
public sealed class IconCatalog(PoeGame game)
{
    private readonly Dictionary<string, IconViewModel> _byName = new(StringComparer.Ordinal);
    private string? _path;
    private Task _loading = Task.CompletedTask;
    private int _version;

    internal event Action? Changed;
    internal IReadOnlyList<IconViewModel> Icons { get; private set; } = [];
    internal string? IconsNote { get; private set; } = "Choose the game file to see the icons.";
    internal IconViewModel? Find(string name) => _byName.GetValueOrDefault(name);

    public Task LoadAsync(string? path)
    {
        if (path != null && path == _path)
            return _loading;
        _path = path;
        return _loading = ReadAsync(path, ++_version);
    }

    private async Task ReadAsync(string? path, int version)
    {
        Icons = [];
        _byName.Clear();
        IconsNote = path == null ? "Choose the game file to see the icons." : "Reading icons from the game file…";
        Changed?.Invoke();
        if (path == null)
            return;

        try
        {
            // The pictures are turned into bitmaps off the window's thread too: there are hundreds of them.
            var (icons, problem) = await Task.Run(() =>
            {
                var (pictures, problem) = MinimapIconPictures.Read(path, game);
                return (pictures.Select(p => new IconViewModel(p.Name, ToBitmap(p.Rgba), p.Rgba is { } px && IsTransparent(px))).ToList(), problem);
            });
            if (version != _version)
            {
                foreach (var icon in icons)
                    icon.Picture?.Dispose();
                return;
            }
            Icons = icons;
            foreach (var icon in icons)
                _byName.TryAdd(icon.Name, icon);
            IconsNote = problem is null ? null : "Could not read the icon pictures, so the list shows names: " + problem;
        }
        catch (Exception e)
        {
            if (version != _version)
                return;
            _path = null;
            IconsNote = "Could not read the icons: " + e.Message;
        }
        Changed?.Invoke();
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
