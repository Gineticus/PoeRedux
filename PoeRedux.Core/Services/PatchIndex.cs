using LibBundle3;
using LibBundle3.Records;
using System.Runtime.CompilerServices;

namespace PoeRedux.Services;

internal sealed class PatchIndex : LibBundle3.Index
{
    private const string Prefix = "Folders/PoeRedux_";
    private const string Suffix = ".bundle.bin";
    private readonly Func<string, bool> _exists;

    public PatchIndex(string path) : base(path, false)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
        _exists = file => Path.Exists(Path.Combine(directory, file));
        SelectWritableBundles();
    }

    public PatchIndex(Stream stream, IBundleFactory factory, PatchArchive archive)
        : base(stream, true, false, factory)
    {
        _exists = file => archive.Root.TryFindNode("Bundles2/" + file, out _);
        SelectWritableBundles();
    }

    private void SelectWritableBundles()
    {
        // LibBundle3 normally registers only LibGGPK3/* as writable when reopening.
        // Never append to the game's bundles or another tool's custom bundles.
        var writable = CustomBundles(this);
        writable.Clear();
        foreach (var bundle in Bundles.Span)
            if (IsOurs(bundle.Path) && _exists(bundle.Path))
                writable.Add(bundle);
    }

    private static bool IsOurs(string path) =>
        path.StartsWith(Prefix, StringComparison.Ordinal) &&
        path.EndsWith(Suffix, StringComparison.Ordinal) &&
        path.Length > Prefix.Length + Suffix.Length &&
        !path.AsSpan(Prefix.Length, path.Length - Prefix.Length - Suffix.Length).ContainsAnyExceptInRange('0', '9');

    protected override Bundle CreateBundle(string path)
    {
        for (var n = 0; ; n++)
        {
            var name = Prefix + n;
            var file = name + Suffix;
            if (!_exists(file) && !Array.Exists(_Bundles, b => b.Path == file))
                return base.CreateBundle(name);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "CustomBundles")]
    private static extern ref List<BundleRecord> CustomBundles(LibBundle3.Index index);
}
