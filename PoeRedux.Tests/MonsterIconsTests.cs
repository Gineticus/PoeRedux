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

    private const string Marker = "version 3\r\nextends \"nothing\"\r\n\r\nMinimapIcon\r\n{\r\n\ticon = \"HeistSpottedPatrol\"\r\n}\r\n";

    private const string TargetMarker = "version 3\r\nextends \"nothing\"\r\n\r\nBaseEvents\r\n{\r\n\tserver_only = true\r\n}\r\n\r\nPositioned\r\n{\r\n\tteam = 1\r\n}\r\n";

    private static readonly string[] Poe1Objects = [.. MonsterIcons.ObjectItems.Select(o => o.Id)];
    private static readonly string[] Poe2Objects = [.. MonsterIcons.ObjectItems.Where(o => o.InPoe2).Select(o => o.Id)];

    /// <summary>The switches that start off: the distant monsters and the Bestiary beasts (PoE 1 only).</summary>
    private static readonly string[] Poe1OffByDefault =
        ["distant", .. MonsterIcons.ObjectItems.Where(o => o.Kind == MonsterIcons.ObjectKind.Beast).Select(o => o.Id)];

    private static void AssertOff(MonsterIcons icons, params string[] ids) => Assert.Equal(ids.Order(), icons.Off.Order());

    private static string TrackerFile(int rarity) => OtFile.Key(MonsterIcons.TrackerTypes[rarity]) + ".ot";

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
            ["data/stats.datc64"] = Table("level", "monster_minimap_icon", "warden_tracker", "is_bestiary_red_beast", "is_bestiary_yellow_beast"),
            ["data/minimapicons.datc64"] = Table("Waypoint", "BlightMonster", "Stash", "BlightBoss", "LootFilterSmallBlueCircle", "LootFilterMediumOrangeCircle", "ExpeditionRegularMonster"),
            [OtFile.Key(MonsterIcons.Poe1MarkerType) + ".ot"] = SyntheticGame.Utf16(Marker),
            [TrackerFile(0)] = SyntheticGame.Utf16(TargetMarker),
            [TrackerFile(1)] = SyntheticGame.Utf16(TargetMarker),
            [TrackerFile(2)] = SyntheticGame.Utf16(TargetMarker),
            [TrackerFile(3)] = SyntheticGame.Utf16(TargetMarker),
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

    /// <summary>The patch with only <paramref name="ids"/> on.</summary>
    private static MonsterIcons Only(PoeGame game, params string[] ids)
    {
        var icons = new MonsterIcons(game);
        icons.Off.Clear();
        foreach (var s in icons.Switches.Where(s => !ids.Contains(s.Id)))
            icons.Off.Add(s.Id);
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
    public void Switches_DependOnTheGame_AndStartOnButDistantAndBeasts()
    {
        var poe1 = new MonsterIcons(PoeGame.PoE1);
        Assert.Equal(["distant", "normal", "magic", "rare", "unique", "bosses", .. Poe1Objects], poe1.Switches.Select(s => s.Id));
        AssertOff(poe1, Poe1OffByDefault);
        Assert.Equal(["distant", "normal", "magic", "rare", "unique", "bosses", .. Poe2Objects], new MonsterIcons(PoeGame.PoE2).Switches.Select(s => s.Id));
        AssertOff(new MonsterIcons(PoeGame.PoE2), "distant");
        Assert.Equal("Shown", poe1.SwitchHeader);
        Assert.Equal("Removed", new Light().SwitchHeader);
    }

    [Fact]
    public void Settings_KeepOnlyWhatDiffersFromTheDefaults()
    {
        var icons = new MonsterIcons(PoeGame.PoE1);
        Assert.Null(icons.SaveSettings());

        icons.Off.Add("rare");
        icons.Off.Add("bosses");
        var saved = icons.SaveSettings()!;
        Assert.Equal("""{"off":["rare","bosses"]}""", saved.ToJsonString());

        var loaded = new MonsterIcons(PoeGame.PoE1);
        loaded.LoadSettings(saved);
        AssertOff(loaded, [.. Poe1OffByDefault, "rare", "bosses"]);

        // Unknown ids are ignored.
        loaded.LoadSettings(new JsonObject { ["off"] = new JsonArray("rare", "nonsense") });
        AssertOff(loaded, [.. Poe1OffByDefault, "rare"]);
        loaded.ResetSettings();
        AssertOff(loaded, Poe1OffByDefault);
    }

    [Fact]
    public void Apply_AddsTheStatsOnce_AndUntickingRestoresTheOriginals()
    {
        var original = Poe1Files();
        using var game = new SyntheticGame(original);
        PatchResult Apply(params IPatch[] patches) => game.Use(index => PatchRunner.Run(index, patches, PoeGame.PoE1));

        var icons = AllOn(PoeGame.PoE1);
        var first = Apply(icons, new MonsterHP());
        Assert.Equal(9, first.FilesWritten); // monster.ot, three boss bases, character.ot and four tracker types
        Assert.Contains("bosses: a Stats block in bosslifebar.ot keeps every monster's component order", icons.Notes);

        var files = game.ReadAll();
        string Text(string path) => SyntheticGame.Text(files[path]);
        var monster = Text(MonsterIcons.MonsterFile);
        Assert.Contains("\titem_drop_slots = 1\r\n\tbase_maximum_energy_shield = 1\r\n\tbase_maximum_life = 1", monster);
        Assert.Contains("\t}\r\n\t" + MonsterIcons.ScriptMarker + "\r\n\tBaseEvents\r\n", monster); // inside client, after Render
        Assert.Equal(["Stats", "Positioned", "Life", "Monster", "client"], OtFile.TopLevelBlocks(monster).Select(b => b.Name));
        Assert.Contains("\t\ton_movement_started = {\r\n", monster);
        Assert.Contains("IfStat( monster_minimap_icon, 0, {}, { this.poeredux_skip = 1; } );", monster);
        Assert.Contains("IfStat( is_bestiary_red_beast, 0, {}, { this.poeredux_skip = 1; } );", monster); // the game draws beasts
        Assert.Contains("IfStat( is_bestiary_yellow_beast, 0, {}, { this.poeredux_skip = 1; } );", monster);
        Assert.Contains("on_spawned_dead = { Call( poeredux_icon_clear ); }", monster);
        Assert.Contains("\t\tIfExists( this.poeredux_skip, {}, () { this.poeredux_monster = 1; } );\r\n", monster);
        Assert.Contains("\t\tIfExists( enemy.poeredux_monster, () {\r\n", Text(TrackerFile(2)));

        // The character makes four trackers; its new client block keeps the Stats line of the tracker switch.
        var character = Text(MonsterIcons.CharacterFile);
        Assert.EndsWith("}\r\n\r\nclient\r\n{\r\n\t" + MonsterIcons.ScriptMarker + "\r\n\tStateMachine\r\n", character[..(character.IndexOf("\tStateMachine\r\n") + 15)]);
        foreach (var mask in new[] { 1, 2, 4, 8 })
            Assert.Contains($"\t\t\tthis.poeredux_tracker_{mask} = SpawnObject( 'Metadata/MiscellaneousObjects/TargetMarker{System.Numerics.BitOperations.Log2((uint)mask) + 1}' );\r\n", character);

        // The marker type runs the game's tracker with the mask and gives monsters in range the picked icon.
        // Each tracker type runs the game's tracker with its mask and gives monsters in range its icon.
        Assert.Equal(original[OtFile.Key(MonsterIcons.Poe1MarkerType) + ".ot"], files[OtFile.Key(MonsterIcons.Poe1MarkerType) + ".ot"]);
        var marker = Text(TrackerFile(2));
        Assert.Equal(["BaseEvents", "Positioned", "client"], OtFile.TopLevelBlocks(marker).Select(b => b.Name));
        Assert.Contains("\t\tAddNamedTask( EnemiesNearbyTracker, 250, 320, 4, 1, 250 );\r\n", marker);
        Assert.Contains($"enemy.poeredux_icon = SpawnObject( '{MonsterIcons.Poe1MarkerType}' );", marker);
        Assert.Contains("enemy.poeredux_icon.SetMinimapIcon( LootFilterMediumOrangeCircle );", marker);
        Assert.Contains("SetMinimapIcon( BlightMonster );", Text(TrackerFile(0)));
        Assert.Contains("AddNamedTask( EnemiesNearbyTracker, 250, 320, 8, 1, 250 );", Text(TrackerFile(3)));
        static int Open(string s) => s.Count(c => c == '{') - s.Count(c => c == '}');
        foreach (var (text, path) in new[] { (monster, MonsterIcons.MonsterFile), (character, MonsterIcons.CharacterFile), (marker, TrackerFile(2)) })
        {
            Assert.DoesNotContain("\n\n", text.Replace("\r\n", "\r")); // every line break is CRLF
            Assert.Equal(Open(SyntheticGame.Text(original[path])), Open(text)); // the scripts add balanced braces
        }
        Assert.Contains("\tset_monster_minimap_icon = 4\r\n}", Text("metadata/monsters/standalonemapboss.ot")); // BlightBoss row 3
        Assert.Contains("\tset_monster_minimap_icon = 4\r\n}", Text("metadata/monsters/bossbase.ot"));
        Assert.EndsWith($"}}\r\n\r\nStats\r\n{{\r\n\t{MonsterIcons.Marker}\r\n\tset_monster_minimap_icon = 4\r\n}}\r\n", Text(MonsterIcons.LifeBarFile));
        Assert.DoesNotContain("warden_tracker", Text(MonsterIcons.CharacterFile)); // the tracker switch is gone
        Assert.Equal(original["metadata/monsters/kaom/kaom.ot"], files["metadata/monsters/kaom/kaom.ot"]);

        // Applying again reads the patched files and changes nothing.
        var again = AllOn(PoeGame.PoE1);
        Assert.Equal(0, Apply(again, new MonsterHP()).FilesWritten);
        Assert.Contains("bosses: a Stats block in bosslifebar.ot keeps every monster's component order", again.Notes);

        var restored = Apply(new MonsterHP());
        Assert.Equal(8, restored.FilesRestored); // monster.ot is written again with the life lines only
        files = game.ReadAll();
        Assert.DoesNotContain(MonsterIcons.Marker, Text(MonsterIcons.MonsterFile));
        Assert.DoesNotContain("poeredux_icon", Text(MonsterIcons.MonsterFile));
        foreach (var path in new[] { MonsterIcons.LifeBarFile, MonsterIcons.CharacterFile, "metadata/monsters/bossbase.ot", TrackerFile(0), TrackerFile(3) })
            Assert.Equal(original[path], files[path]);
    }

    [Fact]
    public void Apply_LeavesTheLifeBarAlone_WhenABlockWouldMoveAComponent()
    {
        // A boss that loads the life bar first and gets a new component before Monster's Stats.
        var files = Poe1Files("metadata/monsters/odd.ot", Boss("Metadata/Monsters/BossLifeBar", "Metadata/Monsters/Mixin", "Metadata/Monsters/Monster"));
        files["metadata/monsters/mixin.ot"] = SyntheticGame.Utf16("version 3\r\nabstract\r\nextends \"nothing\"\r\nBuffs\r\n{\r\n}\r\n");
        using var game = new SyntheticGame(files);

        var icons = Only(PoeGame.PoE1, "bosses");
        var result = game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        Assert.Contains("bosses: bosslifebar.ot left as it is, a Stats block there would change a monster's component order", icons.Notes);
        Assert.Equal(files[MonsterIcons.LifeBarFile], game.ReadAll()[MonsterIcons.LifeBarFile]);
        Assert.Equal(2, result.FilesWritten); // two boss bases; every rarity is off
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
        Assert.Equal(0, result.FilesWritten);
        Assert.Contains("no stat monster_minimap_icon", icons.Notes);
    }

    [Fact]
    public void PickedIcons_AreSavedByName_AndBadNamesAreIgnored()
    {
        var icons = new MonsterIcons(PoeGame.PoE2);
        Assert.Equal("BlightMonster", icons.IconOf("normal"));
        Assert.Equal("LootFilterMediumOrangeCircle", icons.IconOf("rare"));
        Assert.Equal("BlightBoss", icons.IconOf("bosses"));
        Assert.Null(icons.IconOf("nonsense"));

        icons.SetIcon("rare", "RareMonsterAlive");
        icons.SetIcon("bosses", "bad name; x = 1");
        icons.SetIcon("nonsense", "Stash");
        Assert.Null(icons.IconOf("nonsense"));
        Assert.Equal("""{"rareIcon":"RareMonsterAlive"}""", icons.SaveSettings()!.ToJsonString());

        var loaded = new MonsterIcons(PoeGame.PoE2);
        loaded.LoadSettings(new JsonObject { ["off"] = new JsonArray("magic"), ["magicIcon"] = "Stash", ["bossIcon"] = 5 });
        Assert.Equal("Stash", loaded.IconOf("magic"));
        Assert.Equal("BlightBoss", loaded.IconOf("bosses"));
        AssertOff(loaded, "distant", "magic");
        loaded.ResetSettings();
        Assert.Equal("LootFilterSmallBlueCircle", loaded.IconOf("magic"));
        AssertOff(loaded, "distant");
    }

    [Fact]
    public void OldEveryMonsterSettings_TurnOnEveryRarity_WithTheirIcon()
    {
        var loaded = new MonsterIcons(PoeGame.PoE1);
        loaded.LoadSettings(new JsonObject { ["on"] = new JsonArray("all"), ["monsterIcon"] = "Stash", ["uniqueIcon"] = "BlightBoss" });
        AssertOff(loaded, Poe1OffByDefault);
        Assert.Equal(["Stash", "Stash", "Stash", "BlightBoss"], MonsterIcons.Rarities.Select(r => loaded.IconOf(r)));
        Assert.DoesNotContain("all", loaded.SaveSettings()!.ToJsonString());
    }

    [Fact]
    public void Apply_UsesThePickedIcons_AndTheDefaultWhenTheGameLacksOne()
    {
        using var game = new SyntheticGame(Poe1Files());
        var icons = AllOn(PoeGame.PoE1);
        icons.Off.Add("normal");
        icons.Off.Add("distant");
        icons.SetIcon("rare", "Stash");
        icons.SetIcon("magic", "NoSuchIcon"); // falls back to LootFilterSmallBlueCircle
        icons.SetIcon("bosses", "NoSuchIcon"); // falls back to BlightBoss, row 3
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));

        var files = game.ReadAll();
        Assert.Contains("SetMinimapIcon( Stash );", SyntheticGame.Text(files[TrackerFile(2)]));
        Assert.Contains("SetMinimapIcon( LootFilterSmallBlueCircle );", SyntheticGame.Text(files[TrackerFile(1)]));
        Assert.DoesNotContain(MonsterIcons.ScriptMarker, SyntheticGame.Text(files[TrackerFile(0)]));
        var character = SyntheticGame.Text(files[MonsterIcons.CharacterFile]);
        Assert.DoesNotContain("poeredux_tracker_1", character);
        Assert.Contains("poeredux_tracker_8", character);
        Assert.Contains("\tset_monster_minimap_icon = 4\r\n}", SyntheticGame.Text(files["metadata/monsters/bossbase.ot"]));
        Assert.Contains("monsters by rarity: magic LootFilterSmallBlueCircle, rare Stash, unique BlightBoss", icons.Notes);
        Assert.Contains("no minimap icon NoSuchIcon, BlightBoss used", icons.Notes);
        Assert.DoesNotContain("poeredux_icon_far", SyntheticGame.Text(files[MonsterIcons.MonsterFile]));
        Assert.Contains("\t\t\tenemy.poeredux_icon.Delete();\r\n", SyntheticGame.Text(files[TrackerFile(2)]));
    }

    [Fact]
    public void DistantIcons_ShowEveryMonster_UntilATrackerTellsItsRarity()
    {
        using var game = new SyntheticGame(Poe1Files());
        var icons = Only(PoeGame.PoE1, "rare", "distant");
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        Assert.Contains("monsters by rarity: rare LootFilterMediumOrangeCircle; distant ExpeditionRegularMonster", icons.Notes);

        var files = game.ReadAll();
        string Text(string path) => SyntheticGame.Text(files[path]);

        // Every monster that monster.ot marks gets the distant icon when the client makes it.
        var monster = Text(MonsterIcons.MonsterFile);
        Assert.Contains("\t\tIfExists( this.poeredux_monster, () { IfAlive( { Call( poeredux_icon_far ); } ); } );\r\n", monster);
        Assert.Contains("\t\t\tthis.poeredux_icon.SetMinimapIcon( ExpeditionRegularMonster );\r\n", monster);

        // All four trackers run: the rare one sets its icon and gives the distant one back; the others hide it.
        var character = Text(MonsterIcons.CharacterFile);
        foreach (var mask in new[] { 1, 2, 4, 8 })
            Assert.Contains($"this.poeredux_tracker_{mask} = SpawnObject(", character);
        var rare = Text(TrackerFile(2));
        Assert.Contains("\t\t\tenemy.poeredux_icon.SetMinimapIcon( LootFilterMediumOrangeCircle );\r\n", rare);
        Assert.Contains("\t\t\t\tenemy.poeredux_icon.SetMinimapIcon( ExpeditionRegularMonster );\r\n", rare);
        var normal = Text(TrackerFile(0));
        Assert.Contains("AddNamedTask( EnemiesNearbyTracker, 250, 320, 1, 1, 250 );", normal);
        Assert.Contains("\t\tIfExists( enemy.poeredux_icon, () { enemy.poeredux_icon.HideMinimapIcon(); } );\r\n", normal);
        Assert.Contains("\t\t\t\tenemy.poeredux_icon.ShowMinimapIcon();\r\n", normal);
        Assert.DoesNotContain("SpawnObject", normal);
        foreach (var text in new[] { monster, rare, normal })
            Assert.DoesNotContain("\n\n", text.Replace("\r\n", "\r"));
        Assert.Equal(0, normal.Count(c => c == '{') - normal.Count(c => c == '}'));
        Assert.Equal(0, rare.Count(c => c == '{') - rare.Count(c => c == '}'));
    }

    [Fact]
    public void Apply_LeavesMonstersAlone_WhenTheGameHasNoMarkerType()
    {
        var files = Poe1Files();
        files.Remove(OtFile.Key(MonsterIcons.Poe1MarkerType) + ".ot");
        using var game = new SyntheticGame(files);
        var icons = AllOn(PoeGame.PoE1);
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        var after = game.ReadAll();
        Assert.Equal(files[MonsterIcons.MonsterFile], after[MonsterIcons.MonsterFile]);
        Assert.DoesNotContain(MonsterIcons.ScriptMarker, SyntheticGame.Text(after[MonsterIcons.CharacterFile]));
        Assert.Contains($"monsters by rarity: no {OtFile.Key(MonsterIcons.Poe1MarkerType)}.ot, nothing changed", icons.Notes);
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

    /// <summary>A MinimapIcons table with the game's shape: Id, minimap radius, large map radius, then more columns.</summary>
    private static byte[] IconTable(params (string Id, int Radius)[] rows)
    {
        const int width = 34;
        var data = new List<byte>(Enumerable.Repeat((byte)0xBB, 8));
        var table = new List<byte>(BitConverter.GetBytes(rows.Length));
        foreach (var (id, radius) in rows)
        {
            var row = new byte[width];
            BitConverter.GetBytes((ulong)data.Count).CopyTo(row, 0);
            BitConverter.GetBytes(radius).CopyTo(row, 8);
            BitConverter.GetBytes(radius).CopyTo(row, 12);
            BitConverter.GetBytes(250).CopyTo(row, 18);
            table.AddRange(row);
            data.AddRange(Encoding.Unicode.GetBytes(id));
            data.AddRange(new byte[4]);
        }
        return [.. table, .. data];
    }

    [Fact]
    public void IconSizes_AreTheGames_EvenWithOldSizeSettings()
    {
        var files = Poe1Files();
        files["data/minimapicons.datc64"] = IconTable(("Waypoint", 2), ("BlightMonster", 2), ("Stash", 2), ("BlightBoss", 3),
            ("LootFilterSmallBlueCircle", 2), ("LootFilterMediumOrangeCircle", 2), ("ExpeditionRegularMonster", 2));
        using var game = new SyntheticGame(files);
        var icons = new MonsterIcons(PoeGame.PoE1);
        // Sizes could once be picked per icon; a saved size is now ignored and not saved again.
        icons.LoadSettings(new System.Text.Json.Nodes.JsonObject { ["rareSize"] = 5, ["bossSize"] = 1 });
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        Assert.Equal(files["data/minimapicons.datc64"], game.ReadAll()["data/minimapicons.datc64"]);
        Assert.DoesNotContain("rareSize", icons.SaveSettings()?.Select(p => p.Key) ?? []);
    }

    [Fact]
    public void ObjectSwitches_MarkChestsAndBeasts()
    {
        const string BreachChest = "version 3\r\nextends \"Metadata/Chests/Chest\"\r\n\r\nStateMachine\r\n{\r\n\tdefine_shared_state = \"open;\"\r\n}\r\n\r\n" +
                                   "client\r\n{\r\n\tStateMachine\r\n\t{\r\n\t\ton_state_open_1 = { PlayAnimation( open ); }\r\n\t}\r\n}\r\n";
        var files = Poe1Files();
        files["data/minimapicons.datc64"] = Table("Waypoint", "BlightMonster", "Stash", "BlightBoss", "RewardChestBreach");
        files["metadata/chests/breach/brequelchestbase.ot"] = SyntheticGame.Utf16(BreachChest);
        files["metadata/monsters/leaguebestiary/cats/tigerrare.ot"] = SyntheticGame.Utf16(Boss("Metadata/Monsters/Monster"));
        using var game = new SyntheticGame(files);

        var icons = Only(PoeGame.PoE1, "breach", "beast_farric_tiger_alpha");
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));
        Assert.Contains("breach: RewardChestBreach on 1 object types", icons.Notes);
        Assert.Contains("beast_farric_tiger_alpha: BlightBoss on 1 object types", icons.Notes); // tigerrarestandalone.ot is not in this game

        var after = game.ReadAll();
        string Text(string path) => SyntheticGame.Text(after[path]);
        static int Open(string s) => s.Count(c => c == '{') - s.Count(c => c == '}');

        // Breach chest: a client block of its own, after the game's, that marks the chest until it opens.
        var chest = Text("metadata/chests/breach/brequelchestbase.ot");
        Assert.StartsWith(BreachChest, chest);
        Assert.Equal(["StateMachine", "client", "client"], OtFile.TopLevelBlocks(chest).Select(b => b.Name));
        Assert.Contains("\ton_construction_complete = { IfState( open, 1, () {}, () { Call( poeredux_object_show ); } ); }\r\n", chest);
        const string Ends = "IfExists( this.poeredux_object_icon, () { this.poeredux_object_icon.HideMinimapIcon(); this.poeredux_object_icon.Delete(); this.poeredux_object_icon = null; } ); this.poeredux_object_done = 1;";
        Assert.Contains($"\tStateMachine\r\n\t{{\r\n\t\ton_or_create_state_open_1 = {{ {Ends} }}\r\n\t}}\r\n", chest);
        Assert.Contains($"\tChest\r\n\t{{\r\n\t\ton_open = {{ {Ends} }}\r\n\t}}\r\n", chest);
        Assert.Contains($"this.poeredux_object_icon = SpawnObject( '{MonsterIcons.Poe1MarkerType}' );", chest);
        Assert.Contains("this.poeredux_object_icon.SetMinimapIcon( RewardChestBreach );", chest);
        Assert.Equal(0, Open(chest));

        // A beast keeps its marker in poeredux_icon, which the monster script moves, even with every rarity off.
        var beast = Text("metadata/monsters/leaguebestiary/cats/tigerrare.ot");
        Assert.Contains("\t\tthis.poeredux_special = 1;\r\n", beast);
        Assert.DoesNotContain("HideMinimapIcon", beast); // on the beast it lost the marker in game
        Assert.DoesNotContain("IfAlive", beast); // beasts may still be emerging when the client makes them
        Assert.Contains("\t\ton_wake = {\r\n\t\t\tIfDead( {}, {\r\n", beast);
        Assert.Contains("\t\tthis.poeredux_icon.SetMinimapIcon( BlightBoss );\r\n", beast);
        Assert.Contains("\t\t\tthis.poeredux_icon.SetMinimapIcon( BlightBoss );\r\n", beast);
        Assert.Contains("\t\ton_movement_started = {\r\n", Text(MonsterIcons.MonsterFile));
        Assert.Equal(0, Open(beast));
        Assert.Contains("IfExists( enemy.poeredux_special, {}, () {", MonsterIcons.TrackerScript(MonsterIcons.Poe1MarkerType, 2, "Stash", null));
    }

    [Fact]
    public void Wisps_GetMarkersInTheirTypes_AndOneEndInTheirBase()
    {
        const string ResourceBase = "version 3\r\nextends \"nothing\"\r\n\r\nTransitionable\r\n{\r\n    on_transition = { PlayAnimation( end_01 ); }\r\n}\r\n";
        const string Wisp = "version 3\r\nextends \"Metadata/MiscellaneousObjects/Azmeri/AzmeriResourceBase\"\r\n";
        var files = Poe1Files();
        files["data/minimapicons.datc64"] = Table("Waypoint", "BlightMonster", "Stash", "BlightBoss", "LootFilterSmallCyanStar", "LootFilterSmallPurpleStar", "LootFilterSmallYellowStar");
        files["metadata/miscellaneousobjects/azmeri/azmeriresourcebase.ot"] = SyntheticGame.Utf16(ResourceBase);
        foreach (var kind in new[] { "primalist", "voodoo", "warden" })
            foreach (var level in new[] { "", "high", "low" })
                files[$"metadata/miscellaneousobjects/azmeri/azmeriresource{kind}{level}.ot"] = SyntheticGame.Utf16(Wisp);
        using var game = new SyntheticGame(files);
        var icons = Only(PoeGame.PoE1, "azmeri_primalist", "azmeri_voodoo", "azmeri_warden");
        game.Use(index => PatchRunner.Run(index, [icons], PoeGame.PoE1));

        var after = game.ReadAll();
        var resourceBase = SyntheticGame.Text(after["metadata/miscellaneousobjects/azmeri/azmeriresourcebase.ot"]);
        Assert.Contains("on_transition = { IfExists( this.poeredux_object_icon, () {", resourceBase);
        Assert.Contains("PlayAnimation( end_01 ); }", resourceBase);
        var withoutOurBlock = resourceBase[..resourceBase.IndexOf(MonsterIcons.ScriptMarker)];
        Assert.Equal(1, withoutOurBlock.Split("this.poeredux_object_done = 1;").Length - 1); // three wisps, one end

        // The piles out in the open are the base type itself: every size of every kind gets its kind's icon.
        foreach (var (look, show) in new[] { ("primal", 0), ("vodoo", 1), ("warden", 2) })
            foreach (var size in new[] { "", "_sml", "_med", "_big" })
                Assert.Contains($"IfAnimatedObject( 'Metadata/Effects/Spells/monsters_effects/League_Azmeri/resources/wisp_doodads/wisp_{look}{size}.ao', {{ Call( poeredux_look_show_{show} ); }}, {{}} );", resourceBase);
        Assert.Contains("\tpoeredux_look_show_1 = {\r\n", resourceBase);
        Assert.Contains("SetMinimapIcon( LootFilterSmallPurpleStar );", resourceBase[resourceBase.IndexOf("poeredux_look_show_1 = {")..]);
        Assert.Equal(0, resourceBase.Count(c => c == '{') - resourceBase.Count(c => c == '}'));
        var voodoo = SyntheticGame.Text(after["metadata/miscellaneousobjects/azmeri/azmeriresourcevoodoohigh.ot"]);
        Assert.Contains("SetMinimapIcon( LootFilterSmallPurpleStar );", voodoo);
        Assert.DoesNotContain("Transitionable", voodoo);

        Assert.Equal("Azmeri", icons.SectionOf("azmeri_voodoo"));
        Assert.Equal(MonsterIcons.MonstersSection, icons.SectionOf("rare"));
        Assert.Equal(20, MonsterIcons.ObjectItems.Count(o => o.Kind == MonsterIcons.ObjectKind.Beast));
        Assert.Equal(MonsterIcons.ObjectItems.Length, MonsterIcons.ObjectItems.Select(o => o.Id).Distinct().Count());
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
            ["data/balance/minimapicons.datc64"] = Table("BlightBoss", "BlightMonster", "LootFilterSmallBlueCircle", "LootFilterMediumOrangeCircle", "ExpeditionRegularMonster"),
            [OtFile.Key(MonsterIcons.Poe2MarkerType) + ".ot"] = SyntheticGame.Utf16(Marker),
            [TrackerFile(2)] = SyntheticGame.Utf16(TargetMarker),
            [TrackerFile(0)] = SyntheticGame.Utf16(TargetMarker),
            [TrackerFile(1)] = SyntheticGame.Utf16(TargetMarker),
            [TrackerFile(3)] = SyntheticGame.Utf16(TargetMarker),
            [MonsterIcons.MonsterFile] = SyntheticGame.Utf16(Monster),
            ["metadata/monsters/bossbase.ot"] = SyntheticGame.Utf16(WithStats),
            ["metadata/monsters/bossbasestandalone.ot"] = SyntheticGame.Utf16(WithStats),
            [MonsterIcons.LifeBarFile] = SyntheticGame.Utf16(LifeBar),
            [MonsterIcons.CharacterFile] = SyntheticGame.Utf16(Character),
        };
        using var game = new SyntheticGame(files);

        var result = game.Use(index => PatchRunner.Run(index, [AllOn(PoeGame.PoE2)], PoeGame.PoE2));
        Assert.Equal(8, result.FilesWritten); // monster.ot, character.ot, four tracker types and two boss bases
        var after = game.ReadAll();
        var character = SyntheticGame.Text(after[MonsterIcons.CharacterFile]);
        Assert.Contains("SpawnObject( 'Metadata/MiscellaneousObjects/TargetMarker3' )", character);
        Assert.DoesNotContain("warden_tracker", character);
        Assert.Contains($"SpawnObject( '{MonsterIcons.Poe2MarkerType}' )", SyntheticGame.Text(after[TrackerFile(2)]));
        Assert.Equal(files[OtFile.Key(MonsterIcons.Poe2MarkerType) + ".ot"], after[OtFile.Key(MonsterIcons.Poe2MarkerType) + ".ot"]);
        Assert.Contains("enemy.poeredux_icon.ShowMinimapIcon();", SyntheticGame.Text(after[TrackerFile(2)]));

        Assert.Contains("\tset_monster_minimap_icon = 1\r\n}", SyntheticGame.Text(after["metadata/monsters/bossbasestandalone.ot"]));
        Assert.Equal(files[MonsterIcons.LifeBarFile], after[MonsterIcons.LifeBarFile]);
    }
}
