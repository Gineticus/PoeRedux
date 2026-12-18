using LibBundledGGPK3;
using System.Runtime.CompilerServices;

namespace PoeRedux.Services;

public static class GameIndex
{
    /// <summary>Whether <paramref name="path"/> names a file PoE Redux can open: Content.ggpk or _.index.bin.</summary>
    public static bool IsSupported(string path) =>
        path.EndsWith(".ggpk", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Opens the game index of a Steam or Epic install (_.index.bin) or a standalone one (Content.ggpk),
    /// runs <paramref name="action"/> on it, and gives the memory it used back to Windows.
    /// </summary>
    /// <param name="parsePaths">
    /// Whether to read the file paths. Apply needs them to build the file tree. Restore finds files by
    /// path hash and skips this, which saves 2 s on PoE 1 and 3.5 s on PoE 2.
    /// </param>
    public static T Use<T>(string path, bool parsePaths, Func<LibBundle3.Index, T> action) =>
        WithCleanup(() => OpenAndRun(path, parsePaths, action));

    internal static T ReadOnly<T>(string path, Func<LibBundle3.Index, T> read) =>
        WithCleanup(() => OpenReadOnly(path, read));

    // Release the index and decoded resources after the frame holding them has returned.
    private static T WithCleanup<T>(Func<T> run)
    {
        try
        {
            return run();
        }
        finally
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        }
    }

    // Kept out of line, so that nothing in Use still points to the index during the collection.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T OpenAndRun<T>(string path, bool parsePaths, Func<LibBundle3.Index, T> action)
    {
        if (path.EndsWith(".bin", StringComparison.OrdinalIgnoreCase))
        {
            using var index = new PatchIndex(path);
            if (parsePaths)
                index.ParsePaths();
            return action(index);
        }

        if (path.EndsWith(".ggpk", StringComparison.OrdinalIgnoreCase))
        {
            using var ggpk = new PatchArchive(path);
            using var stream = ggpk.OpenIndex(out var factory);
            using var index = new PatchIndex(stream, factory, ggpk);
            if (parsePaths)
                index.ParsePaths();
            return action(index);
        }

        throw new InvalidDataException("The selected file is neither Content.ggpk nor _.index.bin.");
    }

    /// <summary>
    /// The bytes of each file in <paramref name="gamePaths"/>, null for a file the game does not have. The index is
    /// opened for reading and shared, and files are found by path hash without building the path list, so this is
    /// quick and the game may be running.
    /// </summary>
    public static Dictionary<string, byte[]?> ReadFiles(string path, IReadOnlyList<string> gamePaths)
        => OpenReadOnly(path, index => gamePaths.ToDictionary(
            p => p,
            p => index.TryGetFile(p, out var record) ? record.Read().ToArray() : null,
            StringComparer.Ordinal));

    internal static byte[] ReadRequired(this LibBundle3.Index index, string path) =>
        index.TryGetFile(path, out var file) ? file.Read().ToArray()
            : throw new InvalidDataException($"The game has no {path}.");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T OpenReadOnly<T>(string path, Func<LibBundle3.Index, T> read)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (path.EndsWith(".ggpk", StringComparison.OrdinalIgnoreCase))
        {
            using var ggpk = new BundledGGPK(stream, false, false);
            return read(ggpk.Index);
        }
        using var index = new LibBundle3.Index(stream, false, false, new SharedBundleFactory(Path.GetDirectoryName(Path.GetFullPath(path))!));
        return read(index);
    }

    /// <summary>Opens bundles read-only and lets a running game keep them open.</summary>
    private sealed class SharedBundleFactory(string root) : LibBundle3.IBundleFactory
    {
        public LibBundle3.Bundle GetBundle(LibBundle3.Records.BundleRecord record) => new(
            new FileStream(Path.Combine(root, record.Path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete),
            false, record);

        public Stream CreateBundle(string bundlePath) => throw new NotSupportedException("The game files are opened read-only.");

        public bool DeleteBundle(string bundlePath) => throw new NotSupportedException("The game files are opened read-only.");
    }
}
