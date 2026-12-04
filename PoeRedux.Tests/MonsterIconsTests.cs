using PoeRedux.Helpers;
using PoeRedux.Models;
using PoeRedux.Patches;
using PoeRedux.Services;
using System.Text;
using System.Text.Json.Nodes;
using Xunit;

namespace PoeRedux.Tests;

public class MonsterIconsTests
{
    // Shapes of the game's files: the components the server knows, then a client block.
    private const string Monster =
        "version 3\r\nabstract\r\nextends \"nothing\"\r\n\r\nStats\r\n{\r\n\titem_drop_slots = 1\r\n}\r\n\r\n" +
        "Positioned\r\n{\r\n}\r\n\r\nLife\r\n{\r\n}\r\n\r\nMonster\r\n{\r\n}\r\n\r\n" +
        "client\r\n{\r\n\tRender\r\n\t{\r\n\t\ton_hit_bone_group = \"root\" // '}' in a comment\r\n\t}\r\n}\r\n";

    private const string WithStats = "version 3\r\nabstract\r\nextends \"nothing\"\r\n\r\nStats\r\n{\r\n\tx = 1\r\n}\r\n";

    private const string LifeBar =
        "version 3\r\nabstract\r\nextends \"nothing\"\r\n\r\nStateMachine\r\n{\r\n\tdefine_shared_state = \"boss_life_bar;\"\r\n}\r\n\r\n" +
        "client\r\n{\r\n\tStateMachine\r\n\t{\r\n\t\ton_state_boss_life_bar_1 = { Log( 'shown {x}' ); }\r\n\t}\r\n}\r\n";

    private const string Character =
        "version 3\r\nabstract\r\nextends \"nothing\"\r\n\r\nStats\r\n{\r\n\tlevel = 1\r\n\tis_player = 1\r\n}\r\n\r\nPositioned\r\n{\r\n\tteam = 1\r\n}\r\n";

    private static string Boss(params string[] parents) =>
        "version 3\r\n" + string.Concat(parents.Select(p => $"extends \"{p}\"\r\n")) + "\r\nActor\r\n{\r\n}\r\n";

    /// <summary>A table whose rows hold only an Id string, the way Stats and MinimapIcons start.</summary>
    private static byte[] Table(params string[] ids)
    {
        var data = new List<byte>(Enumerable.Repeat((byte)0xBB, 8));
        var rows = new List<byte>(BitConverter.GetBytes(ids.Length));
        foreach (var id in ids)
        {
            rows.AddRange(BitConverter.GetBytes((ulong)data.Count));
            data.AddRange(Encoding.Unicode.GetBytes(id));
            data.AddRange(new byte[4]);
        }
        return [.. rows, .. data];
    }

    private static Dictionary<string, byte[]> Poe1Files(string? extraPath = null, string? extraText = null)
    {
        var files = new Dictionary<string, byte[]>
        {
            ["data/stats.datc64"] = Table("level", "monster_minimap_icon", "warden_tracker"),
            ["data/minimapicons.datc64"] = Table("Waypoint", "BlightMonster", "Stash", "BlightBoss"),
            [MonsterIcons.MonsterFile] = SyntheticGame.Utf16(Monster),
            ["metadata/monsters/standalonemapboss.ot"] = SyntheticGame.Utf16(WithStats),
            ["metadata/monsters/bossbase.ot"] = SyntheticGame.Utf16(WithStats),
            [MonsterIcons.LifeBarFile] = SyntheticGame.Utf16(LifeBar),
            ["metadata/monsters/kaom/kaom.ot"] = SyntheticGame.Utf16(Boss("Metadata/Monsters/Monster", "Metadata/Monsters/BossLifeBar")),
            [MonsterIcons.CharacterFile] = SyntheticGame.Utf16(Character),
        };
        if (extraPath is not null)
            files[extraPath] = SyntheticGame.Utf16(extraText!);
        return files;
    }

    private static MonsterIcons AllOn(PoeGame game)
    {
        var icons = new MonsterIcons(game);
        icons.Off.Clear();
        return icons;
    }

    [Fact]
    public void Blocks_SkipStringsAndComments()
    {
        var blocks = OtFile.TopLevelBlocks(Monster + LifeBar);
        Assert.Equal(["Stats", "Positioned", "Life", "Monster", "client", "StateMachine", "client"], blocks.Select(b => b.Name));
        var info = OtFile.Parse("version 3\r\nabstract\r\nextends \"nothing\"\r\nextends \"Metadata/Monsters/Monster\"\r\n" +
                                "GEAL\r\n{\r\n}\r\nStats {}\r\nserver\r\n{\r\n\tLife {}\r\n}\r\n");
        Assert.True(info.IsAbstract);
        Assert.Equal(["metadata/monsters/monster"], info.Parents);
        Assert.Equal(["Stats"], info.Sections);
    }

    [Fact]
    public void Lines_GoAtTheEndOfTheBlock()
    {
        Assert.Equal("Stats\r\n{\r\n\tx = 1\r\n\ty = 2\r\n}\r\nLife\r\n{\r\n}",
            OtFile.AddToBlock("Stats\r\n{\r\n\tx = 1\r\n}\r\nLife\r\n{\r\n}", "Stats", "\ty = 2\r\n"));
        Assert.Equal("Stats {\r\n\ty = 2\r\n}", OtFile.AddToBlock("Stats {}", "Stats", "\ty = 2\r\n"));
        Assert.Null(OtFile.AddToBlock(LifeBar, "Stats", "\ty = 2\r\n"));
    }

    [Fact]
    public void ComponentOrder_FollowsTheClientRules()
    {
        var types = new Dictionary<string, OtFile.TypeInfo>
        {
            ["metadata/monsters/monster"] = OtFile.Parse(Monster),
            ["metadata/monsters/bosslifebar"] = OtFile.Parse(LifeBar),
            ["metadata/monsters/kaom"] = OtFile.Parse(Boss("Metadata/Monsters/Monster", "Metadata/Monsters/BossLifeBar")),
        };
        Assert.Equal(["Positioned", "Stats", "Life", "Monster", "StateMachine", "Actor"],
            OtFile.ComponentOrder("metadata/monsters/kaom", types));
        Assert.True(OtFile.AddedSectionKeepsOrder(types, "metadata/monsters/bosslifebar", "Stats"));

        // Life bar first and a parent with a new component before Monster: an added Stats block moves Stats forward.
        types["metadata/monsters/mixin"] = OtFile.Parse("version 3\r\nabstract\r\nextends \"nothing\"\r\nBuffs\r\n{\r\n}\r\n");
        types["metadata/monsters/odd"] = OtFile.Parse(
            Boss("Metadata/Monsters/BossLifeBar", "Metadata/Monsters/Mixin", "Metadata/Monsters/Monster"));
        Assert.False(OtFile.AddedSectionKeepsOrder(types, "metadata/monsters/bosslifebar", "Stats"));

        // The same chain in a type the game never creates does not count.
        types["metadata/monsters/odd"] = OtFile.Parse(
            "abstract\r\n" + Boss("Metadata/Monsters/BossLifeBar", "Metadata/Monsters/Mixin", "Metadata/Monsters/Monster"));
        Assert.True(OtFile.AddedSectionKeepsOrder(types, "metadata/monsters/bosslifebar", "Stats"));

        // A parent that is not loaded makes the order unknown.
        types["metadata/monsters/lost"] = OtFile.Parse(Boss("Metadata/Monsters/BossLifeBar", "Metadata/Elsewhere/Base"));
        Assert.False(OtFile.AddedSectionKeepsOrder(types, "metadata/monsters/bosslifebar", "Stats"));
    }

    [Fact]
    public void Switches_DependOnTheGame_AndEveryMonsterStartsOff()
    {
        var poe1 = new MonsterIcons(PoeGame.PoE1);
        Assert.Equal(["bosses", "tracker", "all"], poe1.Switches.Select(s => s.Id));
        Assert.Equal(["all"], poe1.Off);
        Assert.Equal(["bosses", "all"], new MonsterIcons(PoeGame.PoE2).Switches.Select(s => s.Id));
        Assert.Equal("Shown", poe1.SwitchHeader);
        Assert.Equal("Removed", new Light().SwitchHeader);
    }

    [Fact]
    public void Settings_KeepOnlyWhatDiffersFromTheDefaults()
    {
        var icons = new MonsterIcons(PoeGame.PoE1);
        Assert.Null(icons.SaveSettings());

        icons.Off.Remove("all");
        icons.Off.Add("bosses");
        var saved = icons.SaveSettings()!;
        Assert.Equal("""{"off":["bosses"],"on":["all"]}""", saved.ToJsonString());

        var loaded = new MonsterIcons(PoeGame.PoE1);
        loaded.LoadSettings(saved);
        Assert.Equal(["bosses"], loaded.Off);

        // Settings from a version without "on" keep the default; unknown ids are ignored.
        loaded.LoadSettings(new JsonObject { ["off"] = new JsonArray("all", "unique") });
        Assert.Equal(["all"], loaded.Off);
        loaded.ResetSettings();
        Assert.Equal(["all"], loaded.Off);
    }

    [Fact]
    public void Apply_AddsTheStatsOnce_AndUntickingRestoresTheOriginals()
    {
        var original = Poe1Files();
        using var game = new SyntheticGame(original);
        PatchResult Apply(params IPatch[] patches) => game.Use(index => PatchRunner.Run(index, patches, PoeGame.PoE1));

        var icons = AllOn(PoeGame.PoE1);
        var first = Apply(icons, new MonsterHP());
        Assert.Equal(5, first.FilesWritten); // monster.ot, three boss bases and character.ot
        Assert.Contains("bosses: a Stats block in bosslifebar.ot keeps every monster's component order", icons.Notes);

        var files = game.ReadAll();
        string Text(string path) => SyntheticGame.Text(files[path]);
        var monster = Text(MonsterIcons.MonsterFile);
        Assert.Contains("\titem_drop_slots = 1\r\n\tbase_maximum_energy_shield = 1\r\n\tbase_maximum_life = 1", monster);
        Assert.Contains($"\t{MonsterIcons.Marker}\r\n\tmonster_minimap_icon = 2\r\n}}", monster); // BlightMonster is row 1
        Assert.Contains("\tset_monster_minimap_icon = 4\r\n}", Text("metadata/monsters/standalonemapboss.ot")); // BlightBoss row 3
        Assert.Contains("\tset_monster_minimap_icon = 4\r\n}", Text("metadata/monsters/bossbase.ot"));
        Assert.EndsWith($"}}\r\n\r\nStats\r\n{{\r\n\t{MonsterIcons.Marker}\r\n\tset_monster_minimap_icon = 4\r\n}}\r\n", Text(MonsterIcons.LifeBarFile));
        Assert.Contains("\tis_player = 1\r\n\t" + MonsterIcons.Marker + "\r\n\twarden_tracker = 1\r\n}", Text(MonsterIcons.CharacterFile));
        Assert.Equal(original["metadata/monsters/kaom/kaom.ot"], files["metadata/monsters/kaom/kaom.ot"]);

        // Applying again reads the patched files and changes nothing.
        var again = AllOn(PoeGame.PoE1);
        Assert.Equal(0, Apply(again, new MonsterHP()).FilesWritten);
        Assert.Contains("bosses: a Stats block in bosslifebar.ot keeps every monster's component order", again.Notes);

        var restored = Apply(new MonsterHP());
        Assert.Equal(4, restored.FilesRestored); // monster.ot is written again with the life lines only
        files = game.ReadAll();
        Assert.DoesNotContain(MonsterIcons.Marker, Text(MonsterIcons.MonsterFile));
        foreach (var path in new[] { MonsterIcons.LifeBarFile, MonsterIcons.CharacterFile, "metadata/monsters/bossbase.ot" })
            Assert.Equal(original[path], files[path]);
    }

    [Fact]
    public void Apply_LeavesTheLifeBarAlone_WhenABlockWouldMoveAComponent()
    {
        // A boss that loads the life bar first and gets a new component before Monster's Stats.
        var files = Poe1Files("metadata/monsters/odd.ot", Boss("Metadata/Monsters/BossLifeBar", "Metadata/Monsters/Mixin", "Metadata/Monsters/Monster"));
        files["metadata/monsters/mixin.ot"] = SyntheticGame.Utf16("version 3\r\nabstract\r\nextends \"nothing\"\r\nBuffs\r\n{\r\n}\r\n");
        using var game = new SyntheticGame(files);

        var icons = new MonsterIcons(PoeGame.PoE1);
        var result = game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        Assert.Contains("bosses: bosslifebar.ot left as it is, a Stats block there would change a monster's component order", icons.Notes);
        Assert.Equal(files[MonsterIcons.LifeBarFile], game.ReadAll()[MonsterIcons.LifeBarFile]);
        Assert.Equal(3, result.FilesWritten); // two boss bases and character.ot; every monster is off
    }

    [Fact]
    public void Apply_WritesNothing_ForAStatOrIconTheGameDoesNotHave()
    {
        var files = Poe1Files();
        files["data/stats.datc64"] = Table("level", "warden_tracker");
        files["data/minimapicons.datc64"] = Table("Waypoint", "BlightMonster");
        using var game = new SyntheticGame(files);

        var icons = AllOn(PoeGame.PoE1);
        var result = game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        Assert.Equal(1, result.FilesWritten); // only character.ot
        Assert.Contains("no stat monster_minimap_icon", icons.Notes);
    }

    [Fact]
    public void PickedIcons_AreSavedByName_AndBadNamesAreIgnored()
    {
        var icons = new MonsterIcons(PoeGame.PoE2);
        Assert.Equal("BlightMonster", icons.IconOf("all"));
        Assert.Equal("BlightBoss", icons.IconOf("bosses"));
        Assert.Null(icons.IconOf("tracker"));

        icons.SetIcon("all", "RareMonsterAlive");
        icons.SetIcon("bosses", "bad name; x = 1");
        Assert.Equal("""{"monsterIcon":"RareMonsterAlive"}""", icons.SaveSettings()!.ToJsonString());

        var loaded = new MonsterIcons(PoeGame.PoE2);
        loaded.LoadSettings(new JsonObject { ["on"] = new JsonArray("all"), ["monsterIcon"] = "Stash", ["bossIcon"] = 5 });
        Assert.Equal("Stash", loaded.MonsterIcon);
        Assert.Equal("BlightBoss", loaded.BossIcon);
        Assert.Empty(loaded.Off);
        loaded.ResetSettings();
        Assert.Equal("BlightMonster", loaded.MonsterIcon);
        Assert.Equal(["all"], loaded.Off);
    }

    [Fact]
    public void Apply_UsesThePickedIcons_AndTheDefaultWhenTheGameLacksOne()
    {
        using var game = new SyntheticGame(Poe1Files());
        var icons = AllOn(PoeGame.PoE1);
        icons.MonsterIcon = "Stash";      // row 2
        icons.BossIcon = "NoSuchIcon";    // falls back to BlightBoss, row 3
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));

        var files = game.ReadAll();
        Assert.Contains("\tmonster_minimap_icon = 3\r\n}", SyntheticGame.Text(files[MonsterIcons.MonsterFile]));
        Assert.Contains("\tset_monster_minimap_icon = 4\r\n}", SyntheticGame.Text(files["metadata/monsters/bossbase.ot"]));
        Assert.Contains("every monster: monster_minimap_icon = 3 (Stash)", icons.Notes);
        Assert.Contains("no minimap icon NoSuchIcon, BlightBoss used", icons.Notes);
    }

    /// <summary>A BC7 block in mode 6 whose two endpoints are the same colour, so all 16 pixels have it.</summary>
    private static byte[] SolidBc7Block(byte r, byte g, byte b, byte a)
    {
        var bits = new System.Collections.BitArray(128);
        var pos = 0;
        void Put(int value, int count)
        {
            for (var i = 0; i < count; i++)
                bits[pos++] = (value >> i & 1) != 0;
        }
        Put(1 << 6, 7); // mode 6: six zero bits, then a one
        foreach (var c in new[] { r, r, g, g, b, b, a, a })
            Put(c >> 1, 7);
        Put(r & 1, 1); // the p-bit is the low bit of every channel of an endpoint
        Put(r & 1, 1);
        var block = new byte[16];
        bits.CopyTo(block, 0);
        return block;
    }

    private static byte[] Bc7Dds(int width, int height, byte[] block, uint format = 98)
    {
        var dds = new byte[148 + width / 4 * (height / 4) * 16];
        BitConverter.GetBytes(0x20534444u).CopyTo(dds, 0);
        BitConverter.GetBytes(124).CopyTo(dds, 4);
        BitConverter.GetBytes(height).CopyTo(dds, 12);
        BitConverter.GetBytes(width).CopyTo(dds, 16);
        BitConverter.GetBytes(32).CopyTo(dds, 76);
        BitConverter.GetBytes(4).CopyTo(dds, 80);
        Encoding.ASCII.GetBytes("DX10").CopyTo(dds, 84);
        BitConverter.GetBytes(format).CopyTo(dds, 128);
        BitConverter.GetBytes(3).CopyTo(dds, 132);
        BitConverter.GetBytes(1).CopyTo(dds, 140);
        for (var at = 148; at < dds.Length; at += 16)
            block.CopyTo(dds, at);
        return dds;
    }

    [Fact]
    public void IconSheet_DecodesBc7Cells_AndRejectsOtherFiles()
    {
        var sheet = PoeRedux.Data.MinimapIconSheet.Decode(Bc7Dds(64, 64, SolidBc7Block(200, 100, 50, 254)));
        Assert.Equal(1, sheet.CellCount);
        var cell = sheet.Cell(0)!;
        Assert.Equal(64 * 64 * 4, cell.Length);
        for (var i = 0; i < cell.Length; i += 4)
            Assert.Equal(new byte[] { 200, 100, 50, 254 }, cell[i..(i + 4)]);
        Assert.Null(sheet.Cell(1));

        Assert.Throws<InvalidDataException>(() => PoeRedux.Data.MinimapIconSheet.Decode(Bc7Dds(64, 64, new byte[16], format: 71)));
        Assert.Throws<InvalidDataException>(() => PoeRedux.Data.MinimapIconSheet.Decode(Encoding.ASCII.GetBytes("not a dds file at all")));
    }

    [Fact]
    public void IconPictures_AreReadFromTheGameFile()
    {
        using var game = new SyntheticGame(new Dictionary<string, byte[]>
        {
            ["data/minimapicons.datc64"] = Table("Waypoint", "BlightMonster"),
            [PoeRedux.Data.MinimapIconSheet.GamePath] = Bc7Dds(64, 64, SolidBc7Block(10, 20, 30, 254)),
        });
        var (icons, problem) = PoeRedux.Data.MinimapIconPictures.Read(game.IndexPath, PoeGame.PoE1);
        Assert.Null(problem);
        Assert.Equal(["Waypoint", "BlightMonster"], icons.Select(i => i.Name));
        Assert.Equal(new byte[] { 10, 20, 30, 254 }, icons[0].Rgba![..4]);
        Assert.Null(icons[1].Rgba); // the sheet has one cell

        Assert.Throws<InvalidDataException>(() => PoeRedux.Data.MinimapIconPictures.Read(game.IndexPath, PoeGame.PoE2));
    }

    [Fact]
    public void Apply_InPoE2_UsesTheBalanceTablesAndItsBossBases()
    {
        var files = new Dictionary<string, byte[]>
        {
            ["data/balance/stats.datc64"] = Table("monster_minimap_icon"),
            ["data/balance/minimapicons.datc64"] = Table("BlightBoss", "BlightMonster"),
            [MonsterIcons.MonsterFile] = SyntheticGame.Utf16(Monster),
            ["metadata/monsters/bossbase.ot"] = SyntheticGame.Utf16(WithStats),
            ["metadata/monsters/bossbasestandalone.ot"] = SyntheticGame.Utf16(WithStats),
            [MonsterIcons.LifeBarFile] = SyntheticGame.Utf16(LifeBar),
            [MonsterIcons.CharacterFile] = SyntheticGame.Utf16(Character),
        };
        using var game = new SyntheticGame(files);

        var result = game.Use(index => PatchRunner.Run(index, [AllOn(PoeGame.PoE2)], PoeGame.PoE2));
        Assert.Equal(3, result.FilesWritten);
        var after = game.ReadAll();
        Assert.Contains("\tmonster_minimap_icon = 2\r\n}", SyntheticGame.Text(after[MonsterIcons.MonsterFile]));
        Assert.Contains("\tset_monster_minimap_icon = 1\r\n}", SyntheticGame.Text(after["metadata/monsters/bossbasestandalone.ot"]));
        Assert.Equal(files[MonsterIcons.LifeBarFile], after[MonsterIcons.LifeBarFile]);
        Assert.Equal(files[MonsterIcons.CharacterFile], after[MonsterIcons.CharacterFile]);
    }
}
