using LibGGPK3;
using LibGGPK3.Records;
using PoeRedux.Models;
using PoeRedux.Patches;
using PoeRedux.Services;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using Xunit;

namespace PoeRedux.Tests;

public class GgpkTests
{
    private static PatchResult Apply(string path, IPatch[] patches) =>
        GameIndex.Use(path, true, index => PatchRunner.Run(index, patches, PoeGame.PoE2));

    [Fact]
    public void ApplyAndRestoreKeepOriginalBundlesAndNeighbors()
    {
        const string env = "metadata/environmentsettings/a.env";
        const string ui = "metadata/ui/loadingstate/loadingscreen.ui";
        const string other = "data/neighbor.txt";
        var original = new Dictionary<string, byte[]>
        {
            [env] = SyntheticGame.Utf16("{\r\n\t\"fog\": { \"d\": 1 }\r\n}"),
            [ui] = SyntheticGame.Utf16("\r\n<DEFINITIONS>\r\n\r\nbegin Frame\r\n\tid = x;\r\nend\r\n"),
            [other] = [9, 8, 7],
        };
        using var game = new SyntheticGame(original);
        var directory = Path.GetDirectoryName(game.IndexPath)!;
        var path = Path.Combine(directory, "Content.ggpk");
        CreateArchive(path, directory);
        var files = original.Keys.ToArray();
        IPatch[] patches = [new EnvironmentLayers(), new LoadingScreen()];
        var sourceBytes = File.ReadAllBytes(Path.Combine(directory, "Folders", "test", "bundle0.bundle.bin"));
        var applied = Apply(path, [new EnvironmentLayers()]);
        Assert.Equal(1, applied.FilesWritten);
        Assert.Equal(1, Apply(path, patches).FilesWritten);
        var after = GameIndex.ReadFiles(path, files);
        Assert.NotEqual(original[env], after[env]);
        Assert.True(after[ui]!.Length > original[ui].Length);
        Assert.Equal(original[other], after[other]);
        Assert.Equal(0, Apply(path, patches).FilesWritten);
        CheckBundle(0);

        var restored = GameIndex.Use(path, false, index => PatchRunner.Restore(index, PoeGame.PoE2));
        Assert.Equal(2, restored.FilesRestored);
        var contents = GameIndex.ReadFiles(path, files);
        foreach (var name in files)
            Assert.Equal(original[name], contents[name]);
        CheckBundle(1);
        for (var cycle = 0; cycle < 5; cycle++)
        {
            Assert.Equal(2, Apply(path, patches).FilesWritten);
            CheckBundle(0);
            Assert.Equal(2, GameIndex.Use(path, false, index => PatchRunner.Restore(index, PoeGame.PoE2)).FilesRestored);
            CheckBundle(1);
            var restoredFiles = GameIndex.ReadFiles(path, files);
            foreach (var name in files)
                Assert.Equal(original[name], restoredFiles[name]);
        }

        void CheckBundle(int number)
        {
            using var archive = new LibBundledGGPK3.BundledGGPK(path, false);
            Assert.False(archive.Root.TryFindNode("Bundles2/LibGGPK3", out _));
            var records = archive.Index.Bundles.ToArray();
            Assert.Equal(2, records.Length);
            Assert.True(archive.Root.TryFindNode($"Bundles2/Folders/PoeRedux_{number}.bundle.bin", out _));
            Assert.False(archive.Root.TryFindNode($"Bundles2/Folders/PoeRedux_{1 - number}.bundle.bin", out _));
            Assert.Equal($"Folders/PoeRedux_{number}.bundle.bin", records[1].Path);
            Assert.Equal(2, records[1].Files.Count);
            Assert.Equal(records[1].Files.Sum(f => f.Size), records[1].UncompressedSize);
            var bundle = records[0];
            Assert.Equal("Folders/test/bundle0.bundle.bin", bundle.Path);
            Assert.Single(bundle.Files);
            Assert.True(archive.Root.TryFindNode("Bundles2/" + bundle.Path, out var node));
            var file = Assert.IsType<FileRecord>(node);
            Assert.Equal(sourceBytes, file.Read());
            Assert.Equal(Vector256.Create(SHA256.HashData(file.Read())), file.Hash);
        }
    }

    [Fact]
    public void ApplySkipsOccupiedBundleNamesAndLeavesOtherToolsFilesAlone()
    {
        const string env = "metadata/environmentsettings/a.env";
        using var game = new SyntheticGame(new Dictionary<string, byte[]>
        {
            [env] = SyntheticGame.Utf16("{\r\n\t\"fog\": { \"d\": 1 }\r\n}"),
        });
        var directory = Path.GetDirectoryName(game.IndexPath)!;
        var path = Path.Combine(directory, "Content.ggpk");
        var names = new[] { "PsCoreLib_0.bundle.bin", "PoeRedux_0.bundle.bin" };
        byte[] existing = [1, 2, 3];
        foreach (var name in names)
            File.WriteAllBytes(Path.Combine(directory, "Folders", name), existing);
        CreateArchive(path, directory);

        Apply(path, [new EnvironmentLayers()]);
        using (var archive = new LibBundledGGPK3.BundledGGPK(path, false))
        {
            Assert.True(archive.Index.TryGetFile(env, out var record));
            Assert.Equal("Folders/PoeRedux_1.bundle.bin", record.BundleRecord.Path);
        }
        GameIndex.Use(path, false, index => PatchRunner.Restore(index, PoeGame.PoE2));
        using var ggpk = new GGPK(path);
        foreach (var name in names)
        {
            Assert.True(ggpk.Root.TryFindNode("Bundles2/Folders/" + name, out var node));
            Assert.Equal(existing, Assert.IsType<FileRecord>(node).Read());
        }
    }

    [Fact]
    public void SaveAndDisposePreserveIndexAndFoldersHashes()
    {
        const string file = "data/test.txt";
        using var game = new SyntheticGame(new Dictionary<string, byte[]> { [file] = [1, 2] });
        var directory = Path.GetDirectoryName(game.IndexPath)!;
        var path = Path.Combine(directory, "Content.ggpk");
        CreateArchive(path, directory);
        Vector256<byte> before, foldersHash;
        using (var archive = new GGPK(path))
        {
            var root = Assert.IsType<DirectoryRecord>(archive.Root["Bundles2"]);
            before = root["_.index.bin"]!.Hash;
            foldersHash = root["Folders"]!.Hash;
        }

        byte[] replacement = [3, 4, 5];
        GameIndex.Use(path, false, index =>
        {
            Assert.True(index.TryGetFile(file, out var record));
            record.Write(replacement);
            index.Save();
            return 0;
        });

        Assert.Equal(replacement, GameIndex.ReadFiles(path, [file])[file]);
        using var ggpk = new GGPK(path);
        var bundles = Assert.IsType<DirectoryRecord>(ggpk.Root["Bundles2"]);
        var indexFile = Assert.IsType<FileRecord>(bundles["_.index.bin"]);
        Assert.Equal(before, indexFile.Hash);
        Assert.NotEqual(Vector256.Create(SHA256.HashData(indexFile.Read())), indexFile.Hash);
        var custom = Assert.IsType<DirectoryRecord>(bundles["Folders"]);
        Assert.Equal(foldersHash, custom.Hash);
        var bundle = Assert.IsType<FileRecord>(custom["PoeRedux_0.bundle.bin"]);
        Assert.Equal(Vector256.Create(SHA256.HashData(bundle.Read())), bundle.Hash);
        AssertDirectoryHash(bundles);
        AssertDirectoryHash(ggpk.Root);
    }

    [Fact]
    public void NestedIndexUpdatesAncestorsExceptTopLevelFolders()
    {
        using var game = new SyntheticGame(new Dictionary<string, byte[]> { ["data/test.txt"] = [1] });
        var directory = Path.GetDirectoryName(game.IndexPath)!;
        var path = Path.Combine(directory, "Content.ggpk");
        CreateArchive(path, directory);
        Vector256<byte> before;
        byte[] content = [1, 2, 3];
        using (var archive = new PatchArchive(path))
        {
            var bundles = Assert.IsType<DirectoryRecord>(archive.Root["Bundles2"]);
            var folders = Assert.IsType<DirectoryRecord>(bundles["Folders"]);
            before = folders.Hash;
            folders.FindOrAddFile("test/Folders/_.index.bin", out var file, 0);
            file.Write(content);
        }

        using var ggpk = new GGPK(path);
        var top = Assert.IsType<DirectoryRecord>(ggpk.Root["Bundles2"]);
        var updated = Assert.IsType<DirectoryRecord>(top["Folders"]);
        var test = Assert.IsType<DirectoryRecord>(updated["test"]);
        var nested = Assert.IsType<DirectoryRecord>(test["Folders"]);
        Assert.Equal(before, updated.Hash);
        Assert.Equal(Vector256.Create(SHA256.HashData(content)), nested["_.index.bin"]!.Hash);
        AssertDirectoryHash(nested);
        AssertDirectoryHash(test);
        AssertDirectoryHash(top);
        AssertDirectoryHash(ggpk.Root);
    }

    private static void AssertDirectoryHash(DirectoryRecord directory)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var bytes = new byte[32];
        foreach (var child in directory)
        {
            child.Hash.CopyTo(bytes);
            hash.AppendData(bytes);
        }
        Assert.Equal(Vector256.Create(hash.GetHashAndReset()), directory.Hash);
    }

    private static void CreateArchive(string path, string directory)
    {
        // Version 2 GGPK header followed by an empty root directory.
        using (var writer = new BinaryWriter(File.Create(path)))
        {
            writer.Write(28);
            writer.Write("GGPK"u8);
            writer.Write(2);
            writer.Write(28L);
            writer.Write(0L);
            writer.Write(50);
            writer.Write("PDIR"u8);
            writer.Write(1);
            writer.Write(0);
            writer.Write(new byte[32]);
            writer.Write((ushort)0);
        }

        using var ggpk = new GGPK(path);
        foreach (var source in Directory.GetFiles(directory, "*.bin", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(directory, source).Replace('\\', '/');
            ggpk.Root.FindOrAddFile("Bundles2/" + name, out var record, 0);
            record.Write(File.ReadAllBytes(source));
        }
    }
}
