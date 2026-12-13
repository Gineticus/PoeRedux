using LibBundle3;
using LibBundledGGPK3;
using LibGGPK3;
using LibGGPK3.Records;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace PoeRedux.Services;

internal sealed class PatchArchive(string path) : GGPK(path)
{
    public Stream OpenIndex(out IBundleFactory factory)
    {
        if (Root["Bundles2"] is not DirectoryRecord bundles)
            throw new DirectoryNotFoundException("Cannot find Bundles2 in the GGPK.");
        if (bundles["_.index.bin"] is not FileRecord index)
            throw new FileNotFoundException("Cannot find Bundles2/_.index.bin in the GGPK.");

        factory = new GGPKBundleFactory(this, bundles);
        return new IndexStream(index);
    }

    public override void RenewHashes(bool forceRenewRoot = false)
    {
        lock (baseStream)
        {
            // Update children before their parents, including Bundles2 and the archive root.
            var pending = new HashSet<DirectoryRecord>();
            foreach (var changed in dirtyHashes)
                for (var dir = changed; dir != null && pending.Add(dir); dir = dir.Parent) { }

            foreach (var dir in pending.OrderByDescending(Depth))
            {
                if (dir.Parent?.Parent == Root &&
                    dir.Parent.Name.Equals("Bundles2", StringComparison.OrdinalIgnoreCase) &&
                    dir.Name.Equals("Folders", StringComparison.OrdinalIgnoreCase))
                    continue;
                RenewHash(dir, null);
            }
            dirtyHashes.Clear();
        }
    }

    private static int Depth(DirectoryRecord dir)
    {
        var depth = 0;
        while (dir.Parent is { } parent)
        {
            depth++;
            dir = parent;
        }
        return depth;
    }

    // LibGGPK3 exposes only bulk renewal publicly. Use its own single-directory writer.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RenewHash")]
    private static extern void RenewHash(DirectoryRecord directory, Vector256<byte>? hash);

    private sealed class IndexStream(FileRecord record) : GGFileStream(record)
    {
        public override void Flush()
        {
            if (!Modified || _Buffer is null)
                return;

            // Write the updated index while retaining its stored hash.
            Record.Write(_Buffer.GetBuffer().AsSpan(0, (int)_Buffer.Length), Record.Hash);
            Modified = false;
        }
    }
}
