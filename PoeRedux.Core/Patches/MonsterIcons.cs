using LibBundle3.Nodes;
using PoeRedux.Data;
using PoeRedux.Helpers;
using PoeRedux.Models;
using PoeRedux.Services;
using System.Text;
using System.Text.RegularExpressions;

namespace PoeRedux.Patches;

/// <summary>
/// Minimap icons for monsters, drawn by the game itself through stats. The patch only adds lines to Stats blocks and,
/// in PoE 1, one Stats block to the boss life bar base when that is proven not to change any monster's components.
/// </summary>
/// <remarks>
/// <para>The client gives a monster a minimap icon when the monster has the stat monster_minimap_icon, whose value is
/// the MinimapIcons row + 1, read when the client adds the monster to the map; monster_hide_minimap_icon other than 0
/// hides it. The game uses this for Legion and rogue exile rewards: none of the 143 Legion and 79 exile object types
/// of PoE 1 has a MinimapIcon component (LocalExile, Agents/docs/game/legion.md; checked on 4 Dec 2026).</para>
/// <para>The lines of an .ot Stats block are the object's base stats on the client too; Monster Life Bars works the
/// same way. A value the server sends for the same stat wins over the base, so the game's own icons stay.</para>
/// <para>No component is added: the client reads an object's top-level components from the server's data in a fixed
/// order (see <see cref="OtFile"/>), so a MinimapIcon component on monsters would break every monster, and one inside
/// client { } is refused ("Component MinimapIcon does not exist", PoE 2, 4 Dec 2026).</para>
/// </remarks>
public sealed partial class MonsterIcons(PoeGame game) : SwitchPatch
{
    /// <summary>Comment line the patch puts before each line it adds.</summary>
    internal const string Marker = "// PoE Redux: monster icons";

    internal const string MonsterFile = "metadata/monsters/monster.ot";
    internal const string CharacterFile = "metadata/characters/character.ot";
    internal const string LifeBarFile = "metadata/monsters/bosslifebar.ot";

    // Boss bases with a Stats block, checked on 4 Dec 2026. In PoE 2 every one of the 324 boss types inherits one of
    // them. In PoE 1 they reach 250 of 469 boss types (all map bosses); the rest inherit only BossLifeBar.
    private static readonly string[] Poe1BossBases = ["metadata/monsters/standalonemapboss.ot", "metadata/monsters/bossbase.ot"];
    private static readonly string[] Poe2BossBases = ["metadata/monsters/bossbase.ot", "metadata/monsters/bossbasestandalone.ot"];

    /// <summary>Icons used until the player picks others: a small red dot and the red boss "sun".</summary>
    public const string DefaultMonsterIcon = "BlightMonster";
    public const string DefaultBossIcon = "BlightBoss";

    private readonly List<string> _notes = [];

    public override string Id => "monster-icons";
    public override string Name => "Monster Icons";
    public override string Description => "Monsters on the minimap";
    public override PatchGroup Group => PatchGroup.MapAndCamera;
    public override string SwitchHeader => "Shown";

    /// <summary>The game this patch was made for; the icon list comes from its tables.</summary>
    public PoeGame Game => game;

    /// <summary>What the last <see cref="Collect"/> found and decided, for the run log.</summary>
    public IReadOnlyList<string> Notes => _notes;

    /// <summary>Id of the MinimapIcons row shown for every monster. Looked up when the patch runs.</summary>
    public string MonsterIcon { get; set; } = DefaultMonsterIcon;

    /// <summary>Id of the MinimapIcons row shown for bosses.</summary>
    public string BossIcon { get; set; } = DefaultBossIcon;

    /// <summary>The switches that show an icon the player can pick, and the icon each one uses now.</summary>
    public string? IconOf(string switchId) => switchId switch
    {
        "all" => MonsterIcon,
        "bosses" => BossIcon,
        _ => null,
    };

    public void SetIcon(string switchId, string icon)
    {
        if (!IsIconName(icon))
            return;
        if (switchId == "all")
            MonsterIcon = icon;
        else if (switchId == "bosses")
            BossIcon = icon;
    }

    // MinimapIcons Ids are letters, digits and underscores ("G4_4_2BossActive").
    private static bool IsIconName(string? name) =>
        name is { Length: > 0 and <= 100 } && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    public override System.Text.Json.Nodes.JsonObject? SaveSettings()
    {
        var settings = base.SaveSettings();
        if (MonsterIcon != DefaultMonsterIcon)
            (settings ??= [])["monsterIcon"] = MonsterIcon;
        if (BossIcon != DefaultBossIcon)
            (settings ??= [])["bossIcon"] = BossIcon;
        return settings;
    }

    public override void LoadSettings(System.Text.Json.Nodes.JsonObject settings)
    {
        base.LoadSettings(settings);
        if (settings["monsterIcon"]?.GetValueKind() == System.Text.Json.JsonValueKind.String && settings["monsterIcon"]!.GetValue<string>() is var monster && IsIconName(monster))
            MonsterIcon = monster;
        if (settings["bossIcon"]?.GetValueKind() == System.Text.Json.JsonValueKind.String && settings["bossIcon"]!.GetValue<string>() is var boss && IsIconName(boss))
            BossIcon = boss;
    }

    public override void ResetSettings()
    {
        base.ResetSettings();
        MonsterIcon = DefaultMonsterIcon;
        BossIcon = DefaultBossIcon;
    }

    public override IReadOnlyList<PatchSwitch> Switches => field ??= CreateSwitches();

    private List<PatchSwitch> CreateSwitches()
    {
        // Each switch edits its own files in Collect, so the text edit of the base class is not used.
        static string Unchanged(string text) => text;
        var switches = new List<PatchSwitch> { new("bosses", "Bosses", Unchanged) };
        if (game == PoeGame.PoE1)
            switches.Add(new("tracker", "Rare and unique monsters within 120 meters", Unchanged));
        switches.Add(new("all", "Every monster", Unchanged, OnByDefault: false));
        return switches;
    }

    public override void Collect(DirectoryNode root, PatchPlan plan)
    {
        _notes.Clear();
        var on = OnSwitches.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        if (on.Count == 0)
            return;

        var stats = ReadIds(root, (game == PoeGame.PoE2 ? "data/balance/" : "data/") + "stats.datc64");
        var icons = ReadIds(root, MinimapIconPictures.TablePath(game));
        if (stats is null || icons is null)
        {
            _notes.Add("stats.datc64 or minimapicons.datc64 not found, nothing changed");
            return;
        }

        // A stat or icon the game no longer has is never written: the client could refuse the file. A picked icon
        // that a game update removed is replaced by the default one.
        int Icon(string picked, string fallback)
        {
            var row = icons.IndexOf(picked);
            if (row < 0 && picked != fallback)
            {
                _notes.Add($"no minimap icon {picked}, {fallback} used");
                row = icons.IndexOf(fallback);
            }
            if (row < 0)
                _notes.Add($"no minimap icon {fallback}");
            return row + 1;
        }
        bool HasStat(string id)
        {
            var found = stats.Contains(id);
            if (!found)
                _notes.Add($"no stat {id}");
            return found;
        }

        if (on.Contains("all") && HasStat("monster_minimap_icon") && Icon(MonsterIcon, DefaultMonsterIcon) is > 0 and var monsterIcon
            && GameTree.FindFile(root, MonsterFile) is { } monster)
        {
            _notes.Add($"every monster: monster_minimap_icon = {monsterIcon} ({icons[monsterIcon - 1]})");
            plan.Add(monster, Utf16.Edit(text => AddStat(text, $"monster_minimap_icon = {monsterIcon}")));
        }

        if (on.Contains("bosses") && HasStat("monster_minimap_icon") && Icon(BossIcon, DefaultBossIcon) is > 0 and var bossIcon)
        {
            // set_ replaces the inherited value instead of adding to it (the game writes 3729 such lines in PoE 1).
            var line = $"set_monster_minimap_icon = {bossIcon}";
            _notes.Add($"bosses: {line} ({icons[bossIcon - 1]})");
            foreach (var path in game == PoeGame.PoE2 ? Poe2BossBases : Poe1BossBases)
            {
                if (GameTree.FindFile(root, path) is { } file)
                    plan.Add(file, Utf16.Edit(text => AddStat(text, line)));
            }
            if (game == PoeGame.PoE1 && GameTree.FindFile(root, LifeBarFile) is { } lifeBar)
            {
                var blockKeepsOrder = LifeBarBlockKeepsOrder(root);
                _notes.Add(blockKeepsOrder
                    ? "bosses: a Stats block in bosslifebar.ot keeps every monster's component order"
                    : "bosses: bosslifebar.ot left as it is, a Stats block there would change a monster's component order");
                plan.Add(lifeBar, Utf16.Edit(text =>
                    text.Contains(Marker, StringComparison.Ordinal) ? null
                    : OtFile.AddToBlock(text, "Stats", Lines(line)) ?? (blockKeepsOrder ? AddStatsBlock(text, line) : null)));
            }
        }

        if (on.Contains("tracker") && game == PoeGame.PoE1 && HasStat("warden_tracker")
            && GameTree.FindFile(root, CharacterFile) is { } character)
        {
            _notes.Add("rare and unique monsters: warden_tracker = 1");
            plan.Add(character, Utf16.Edit(text => AddStat(text, "warden_tracker = 1")));
        }
    }

    /// <summary>The first column (the Id) of every row of a table, or null when the table is missing or unreadable.</summary>
    private static List<string>? ReadIds(DirectoryNode root, string path)
    {
        if (GameTree.FindFile(root, path) is not { } file)
            return null;
        try
        {
            var table = new Dat64(file.Record.Read().ToArray());
            var ids = new List<string>(table.RowCount);
            for (var row = 0; row < table.RowCount; row++)
                ids.Add(table.String(row, 0));
            return ids;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static string Lines(string line) => $"\t{Marker}\r\n\t{line}\r\n";

    /// <summary>Adds the line at the end of the file's Stats block, once; null when there is no Stats block.</summary>
    internal static string? AddStat(string text, string line) =>
        text.Contains(Marker, StringComparison.Ordinal) ? null : OtFile.AddToBlock(text, "Stats", Lines(line));

    /// <summary>A new Stats block at the end of the file, after the client block.</summary>
    internal static string AddStatsBlock(string text, string line) =>
        text + (text.EndsWith('\n') ? "" : "\r\n") + "\r\nStats\r\n{\r\n" + Lines(line) + "}\r\n";

    /// <summary>
    /// True when a Stats block added to bosslifebar.ot leaves the component order of every monster type that the game
    /// creates unchanged. All .ot files under metadata/monsters are read as they are now, with a block this patch added
    /// before taken out; on 4 Dec 2026 every PoE 1 type that inherits BossLifeBar lived there, and a chain that leads
    /// outside counts as a change. The order changed only for five abstract types then.
    /// </summary>
    private static bool LifeBarBlockKeepsOrder(DirectoryNode root)
    {
        if (GameTree.FindDirectory(root, "metadata/monsters") is not { } monsters)
            return false;
        var records = GameTree.FindFiles(monsters, ".ot").Select(f => f.Record).ToList();
        var types = new Dictionary<string, OtFile.TypeInfo>(StringComparer.Ordinal);
        try
        {
            PatchRunner.ReadFiles(records, (i, bytes) =>
            {
                var text = Encoding.Unicode.GetString(bytes).TrimStart('\uFEFF');
                if (records[i].Path == LifeBarFile)
                    text = OurStatsBlock().Replace(text, "");
                var info = OtFile.Parse(text);
                lock (types)
                    types[OtFile.Key(records[i].Path)] = info;
            });
        }
        catch (Exception)
        {
            // A file that cannot be read leaves the order unknown, so the block is not added.
            return false;
        }
        return OtFile.AddedSectionKeepsOrder(types, OtFile.Key(LifeBarFile), "Stats");
    }

    [GeneratedRegex(@"\r\nStats\r\n\{\r\n\t// PoE Redux: monster icons\r\n\t[^\r\n]*\r\n\}\r\n")]
    private static partial Regex OurStatsBlock();
}
