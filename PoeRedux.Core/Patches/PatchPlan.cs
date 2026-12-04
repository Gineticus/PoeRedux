using LibBundle3.Nodes;
using LibBundle3.Records;

namespace PoeRedux.Patches;

/// <summary>
/// Returns the new content of a file, or <see langword="null"/> to leave it as it is.
/// Must not modify <paramref name="content"/>.
/// </summary>
public delegate byte[]? FileTransform(byte[] content);

/// <summary>
/// Files that the selected patches change, each with its transforms in patch order.
/// </summary>
public sealed class PatchPlan
{
    private readonly Dictionary<FileRecord, PlannedFile> _byRecord = [];
    private readonly List<PlannedFile> _files = [];

    public IReadOnlyList<PlannedFile> Files => _files;

    /// <summary>The patch whose transforms <see cref="Add(FileRecord, FileTransform)"/> adds now, by its place in the run.</summary>
    public int Patch { get; set; }

    public void Add(FileNode file, FileTransform transform) => Add(file.Record, transform);

    public void Add(FileRecord record, FileTransform transform)
    {
        if (!_byRecord.TryGetValue(record, out var planned))
        {
            planned = new PlannedFile(record);
            _byRecord.Add(record, planned);
            _files.Add(planned);
        }
        planned.Transforms.Add((transform, Patch));
    }
}

public sealed class PlannedFile(FileRecord record)
{
    public FileRecord Record { get; } = record;
    /// <summary>The transforms in order, each with the patch that added it.</summary>
    public List<(FileTransform Transform, int Patch)> Transforms { get; } = [];

    /// <summary>
    /// Runs the transforms in order, each on the output of the previous one, and marks in <paramref name="changed"/>
    /// every patch whose transform changed the content. Runs on several threads at once: it only ever sets entries.
    /// </summary>
    /// <returns>The final content, or <see langword="null"/> if it is byte-for-byte the same as <paramref name="original"/>.</returns>
    public byte[]? Apply(byte[] original, bool[]? changed = null)
    {
        var current = original;
        foreach (var (transform, patch) in Transforms)
        {
            if (transform(current) is not { } result || result.AsSpan().SequenceEqual(current))
                continue;
            current = result;
            if (changed is not null)
                Volatile.Write(ref changed[patch], true);
        }
        return current.AsSpan().SequenceEqual(original) ? null : current;
    }
}
