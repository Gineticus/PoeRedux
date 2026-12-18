using LibBundle3;
using LibBundle3.Records;
using System.Runtime.CompilerServices;

namespace PoeRedux.Services;

internal sealed class PatchIndex : LibBundle3.Index
{
    private const string Prefix = "Folders/PoeRedux_";
    private const string Suffix = ".bundle.bin";
    private readonly Func<string, bool> _exists;
    private readonly Queue<BundleRecord> _reusable = new();
    private readonly List<string> _staged = [];
    private readonly List<string> _retired = [];
    private int _nextBundle;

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
        _nextBundle = 0;
        // LibBundle3 normally registers only LibGGPK3/* as writable when reopening.
        // Never append to the game's bundles or another tool's custom bundles.
        var writable = CustomBundles(this);
        writable.Clear();
        foreach (var bundle in Bundles.Span)
            if (IsOurs(bundle.Path) && _exists(bundle.Path) && bundle.Files.Count > 0)
                writable.Add(bundle);
    }

    // FileRecord.Write appends after the last live offset. Rebuild touched bundles instead,
    // keeping their old files on disk until the new index has been flushed.
    public void PrepareWrites(IEnumerable<FileRecord> changes)
    {
        var replacing = changes.ToHashSet();
        var writable = CustomBundles(this);
        var touched = replacing.Select(f => f.BundleRecord).ToHashSet();
        touched.IntersectWith(writable);
        // Empty slots between live bundles cannot be removed without renumbering unrelated records.
        foreach (var old in _Bundles)
            if (touched.Contains(old) || (old.Files.Count == 0 && IsOurs(old.Path) && _exists(old.Path)))
                _reusable.Enqueue(old);
        if (touched.Count == 0) return;

        writable.Clear();
        foreach (var old in touched.OrderBy(b => b.BundleIndex))
        {
            // Write redirects the record, mutating old.Files. Snapshot only the survivors.
            var keep = old.Files.Where(f => !replacing.Contains(f)).OrderBy(f => f.Offset).ToArray();
            if (keep.Length == 0)
                continue;
            using var source = bundleFactory.GetBundle(old);
            foreach (var file in keep)
                file.Write(file.Read(source).Span);
        }
    }

    public override void Save(Oodle.Compressor compressor = Oodle.Compressor.Mermaid,
        Oodle.CompressionLevel compressionLevel = Oodle.CompressionLevel.Normal)
    {
        // A smaller result can leave empty slots. Only trim the tail: other records have fixed indices.
        var count = _Bundles.Length;
        // Slots are queued in index order and reused from the front.
        var unused = _reusable.ToArray();
        for (var i = unused.Length - 1; i >= 0 && unused[i].BundleIndex == count - 1; i--)
            _retired.Add(_Bundles[--count].Path);
        Array.Resize(ref _Bundles, count);
        _reusable.Clear();
        // Once the index write begins, it may reference these files even if Save throws.
        _staged.Clear();
        base.Save(compressor, compressionLevel);
        foreach (var path in _retired)
            bundleFactory.DeleteBundle(path);
        _retired.Clear();
        SelectWritableBundles();
    }

    public override void Dispose()
    {
        base.Dispose();
        // An interrupted write before Save leaves the original index and bundles intact.
        foreach (var path in _staged)
            bundleFactory.DeleteBundle(path);
        _staged.Clear();
    }

    private static bool IsOurs(string path) =>
        path.StartsWith(Prefix, StringComparison.Ordinal) &&
        path.EndsWith(Suffix, StringComparison.Ordinal) &&
        path.Length > Prefix.Length + Suffix.Length &&
        !path.AsSpan(Prefix.Length, path.Length - Prefix.Length - Suffix.Length).ContainsAnyExceptInRange('0', '9');

    protected override Bundle CreateBundle(string path)
    {
        while (true)
        {
            var name = Prefix + _nextBundle++;
            var file = name + Suffix;
            if (_exists(file) || Array.Exists(_Bundles, b => b.Path == file))
                continue;
            if (!_reusable.TryDequeue(out var old))
            {
                var added = base.CreateBundle(name);
                _staged.Add(file);
                return added;
            }

            var record = new Replacement(name, this, old.BundleIndex);
            var bundle = new WritableBundle(bundleFactory.CreateBundle(file), record);
            _staged.Add(file);
            _Bundles[old.BundleIndex] = record;
            _retired.Add(old.Path);
            return bundle;
        }
    }

    private sealed class Replacement(string name, PatchIndex index, int slot) : BundleRecord(name, 0, index, slot);
    private sealed class AddedFile : FileRecord
    {
        public AddedFile(ulong hash, BundleRecord initial, string path) : base(hash, initial, 0, 0) => Path = path;
    }

    // The client looks up resources by path hash. Keep the game's compressed directory list intact.
    internal void WriteObject(string path, byte[] content)
    {
        var hash = NameHash(path);
        var file = new AddedFile(hash, new Replacement("PoeRedux", this, -1), path);
        _Files.Add(hash, file);
        file.Write(content);
    }

    internal static bool IsReduxFile(FileRecord record) => IsOurs(record.BundleRecord.Path);

    internal void RemoveObject(FileRecord record)
    {
        if (!IsReduxFile(record) || !_Files.Remove(record.PathHash) || !BundleFiles(record.BundleRecord).Remove(record))
            throw new InvalidDataException("Cannot detach Redux object from its bundle.");
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_Files")]
    private static extern ref List<FileRecord> BundleFiles(BundleRecord bundle);
    private sealed class WritableBundle(Stream stream, BundleRecord record) : Bundle(stream, record);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "CustomBundles")]
    private static extern ref List<BundleRecord> CustomBundles(LibBundle3.Index index);
}
