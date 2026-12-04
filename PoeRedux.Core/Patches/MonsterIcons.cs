using LibBundle3.Nodes;
using PoeRedux.Data;
using PoeRedux.Helpers;
using PoeRedux.Models;
using PoeRedux.Services;
using System.Text;
using System.Text.RegularExpressions;

namespace PoeRedux.Patches;

/// <summary>
/// Minimap icons for monsters. Bosses work through a stat: the patch only adds lines to Stats blocks
/// and, in PoE 1, one Stats block to the boss life bar base when that is proven not to change any monster's components.
/// The rarity switches add client scripts: trackers that find monsters by rarity, and markers with an icon that follow
/// each monster (see <see cref="TrackerScript"/>).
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

    /// <summary>
    /// Comment line before each script of the rarity switches. It must not contain <see cref="Marker"/>: a file can get
    /// both, and <see cref="AddStat"/> adds nothing to a file that holds Marker.
    /// </summary>
    internal const string ScriptMarker = "// PoE Redux: rarity icons";

    /// <summary>The rarity switches; the bit 1 &lt;&lt; index is the rarity in the RarityMask of EnemiesNearbyTracker.</summary>
    internal static readonly string[] Rarities = ["normal", "magic", "rare", "unique"];

    // Object types that draw nothing but a minimap icon: no Render, no Targetable. Copies made with SpawnObject are the
    // markers. Checked on 4 Dec 2026. The game has no Metadata/Test/Marker (looked up by path hash in both games).
    internal const string Poe1MarkerType = "Metadata/Terrain/Leagues/Heist/Objects/HeistPatrolMinimapIcon";
    // In PoE 2 monsters show only within about the minimap's radius, because the client learns of a monster only that
    // close: a marker left behind when the player walks away stays on the minimap (checked in game on 4 Dec 2026), so
    // markers are not cut off by distance. No script can mark a monster the client does not know. Tried before that
    // was clear, none of which helped: BossRoomMinimapIcon, TowerBlockageIcon and Doodad as marker types,
    // RevealMinimapInRadius( 30 ) on the marker, the game's own icon from monster_minimap_icon, view_distance = "9999"
    // in the marker's MinimapIcon block (as PoeSmoother's markers have), clearing the byte after the two radii in
    // minimapicons.datc64 (0 for Checkpoint and Waypoint, 1 for RitualRune and our icons), and distant markers for
    // sleeping monsters.
    internal const string Poe2MarkerType = "Metadata/Terrain/Gallows/Leagues/Incursion/Objects/MinimapIcons/IncursionRoomMinimapIcon";

    /// <summary>
    /// The tracker type of each rarity, in the order of <see cref="Rarities"/>. EnemiesNearbyTracker finds the enemies
    /// of the object that runs it, so a tracker must be on the player's team: these four types are only BaseEvents and
    /// Positioned { team = 1 }, the same in both games, and no game script uses them (checked on 4 Dec 2026). A copy of
    /// a type on the monsters' team (team 0, as the first version used) finds nothing.
    /// </summary>
    internal static readonly string[] TrackerTypes =
    [
        "Metadata/MiscellaneousObjects/TargetMarker1",
        "Metadata/MiscellaneousObjects/TargetMarker2",
        "Metadata/MiscellaneousObjects/TargetMarker3",
        "Metadata/MiscellaneousObjects/TargetMarker4",
    ];

    /// <summary>
    /// Ranges of EnemiesNearbyTracker: a monster nearer than the inner one gets its rarity's icon, one farther than the
    /// outer one loses it. These are PoeSmoother's. The engine caps the range somewhere between 150 and 250, measured
    /// in game on 4 Dec 2026: 50, 100, 150 and 250 each reached farther than the one before, while 250, 400, 600, 800
    /// and 1000 all reached as far. Distant icons showed that the client knows monsters much farther away.
    /// </summary>
    internal const int TrackerInnerRange = 250;
    internal const int TrackerOuterRange = 320;

    /// <summary>Milliseconds between the tracker's checks (the last argument; the Orchid Spider uses 750).</summary>
    internal const int TrackerInterval = 250;

    /// <summary>Seconds between moves of a marker while its monster walks.</summary>
    internal const string FollowTick = "0.05";

    /// <summary>Seconds between moves of the trackers to the player.</summary>
    internal const string TrackerTick = "0.1";

    /// <summary>
    /// Icons used until the player picks others: the monsters' (each exists in both games), then every object's
    /// (MonsterIcons.Objects.cs). Built on first use, as the objects are a static field of another file.
    /// </summary>
    private static Dictionary<string, string> DefaultIcons => field ??= new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["bosses"] = "BlightBoss",
        ["normal"] = "BlightMonster",
        ["magic"] = "LootFilterSmallBlueCircle",
        ["rare"] = "LootFilterMediumOrangeCircle",
        ["unique"] = "BlightBoss",
        ["distant"] = "ExpeditionRegularMonster",
    }.Concat(ObjectItems.Select(o => KeyValuePair.Create(o.Id, o.DefaultIcon))).ToDictionary(StringComparer.Ordinal);

    private readonly Dictionary<string, string> _icons = new(DefaultIcons, StringComparer.Ordinal);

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

    /// <summary>The icon a switch shows (an Id of the MinimapIcons table), or null for a switch without one.</summary>
    public string? IconOf(string switchId) => _icons.GetValueOrDefault(switchId);

    /// <summary>The icon a switch shows until the player picks another one.</summary>
    public static string? DefaultIconOf(string switchId) => DefaultIcons.GetValueOrDefault(switchId);

    public void SetIcon(string switchId, string icon)
    {
        if (IsIconName(icon) && _icons.ContainsKey(switchId))
            _icons[switchId] = icon;
    }

    // MinimapIcons Ids are letters, digits and underscores ("G4_4_2BossActive"). The name goes into a script as is.
    private static bool IsIconName(string? name) =>
        name is { Length: > 0 and <= 100 } && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private static string SettingKey(string switchId) => switchId == "bosses" ? "bossIcon" : switchId + "Icon";

    public override System.Text.Json.Nodes.JsonObject? SaveSettings()
    {
        var settings = base.SaveSettings();
        foreach (var (id, icon) in _icons)
        {
            if (icon != DefaultIcons[id])
                (settings ??= [])[SettingKey(id)] = icon;
        }
        return settings;
    }

    public override void LoadSettings(System.Text.Json.Nodes.JsonObject settings)
    {
        base.LoadSettings(settings);
        static string? Name(System.Text.Json.Nodes.JsonNode? node) =>
            node?.GetValueKind() == System.Text.Json.JsonValueKind.String && node.GetValue<string>() is var name && IsIconName(name) ? name : null;

        // Before the rarity switches, one switch "all" put one icon ("monsterIcon") on every monster.
        var oldIcon = Name(settings["monsterIcon"]);
        var oldAllOn = settings["on"] is System.Text.Json.Nodes.JsonArray on
                       && on.Any(n => n?.GetValueKind() == System.Text.Json.JsonValueKind.String && n.GetValue<string>() == "all");
        foreach (var id in Rarities)
        {
            if (oldIcon is not null)
                _icons[id] = oldIcon;
            if (oldAllOn)
                Off.Remove(id);
        }

        foreach (var id in _icons.Keys.ToList())
        {
            if (Name(settings[SettingKey(id)]) is { } icon)
                _icons[id] = icon;
        }
    }

    public override void ResetSettings()
    {
        base.ResetSettings();
        foreach (var (id, icon) in DefaultIcons)
            _icons[id] = icon;
    }

    public override IReadOnlyList<PatchSwitch> Switches => field ??= CreateSwitches();

    private List<PatchSwitch> CreateSwitches()
    {
        // Each switch edits its own files in Collect, so the text edit of the base class is not used.
        static string Unchanged(string text) => text;
        // The distant monsters, then normal up to bosses. Every switch starts on but the distant monsters and the
        // Bestiary beasts.
        var switches = new List<PatchSwitch>
        {
            new("distant", "Unknown", Unchanged, OnByDefault: false),
            new("normal", "Normal", Unchanged),
            new("magic", "Magic", Unchanged),
            new("rare", "Rare", Unchanged),
            new("unique", "Unique", Unchanged),
            new("bosses", "Bosses", Unchanged),
        };
        foreach (var group in Objects)
            switches.Add(new(group.Id, group.Name, Unchanged, OnByDefault: group.Kind != ObjectKind.Beast));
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
        var iconRows = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var row = 0; row < icons.Count; row++)
            iconRows.TryAdd(icons[row], row);

        // A stat or icon the game no longer has is never written: the client could refuse the file. A picked icon
        // that a game update removed is replaced by the default one.
        string? PickedIcon(string id)
        {
            string picked = _icons[id], fallback = DefaultIcons[id];
            if (iconRows.ContainsKey(picked))
                return picked;
            if (picked != fallback)
                _notes.Add($"no minimap icon {picked}, {fallback} used");
            if (iconRows.ContainsKey(fallback))
                return fallback;
            _notes.Add($"no minimap icon {fallback}");
            return null;
        }
        var hasIconStat = stats.Contains("monster_minimap_icon");
        if (!hasIconStat)
            _notes.Add("no stat monster_minimap_icon");

        var markerType = game == PoeGame.PoE2 ? Poe2MarkerType : Poe1MarkerType;
        var markerPath = OtFile.Key(markerType) + ".ot";
        // Bestiary beasts have an icon from the game through these stats: no rarity or distant marker for them.
        var beastStats = new[] { "is_bestiary_red_beast", "is_bestiary_yellow_beast" }.Where(stats.Contains).ToList();
        var monsterScriptAdded = false;

        // Monsters by rarity. Distant monsters: every monster gets a marker with the distant icon as soon as the client
        // knows it; a tracker changes the icon to its rarity's (or hides it, for a rarity that is off) up close.
        var rarityIcons = Rarities.Select(id => on.Contains(id) ? PickedIcon(id) : null).ToArray();
        var farIcon = on.Contains("distant") ? PickedIcon("distant") : null;
        if (hasIconStat && (farIcon is not null || rarityIcons.Any(i => i is not null)))
        {
            // A tracker per shown rarity; with distant icons also one per rarity that is off, which hides them.
            var trackers = Enumerable.Range(0, Rarities.Length).Where(r => rarityIcons[r] is not null || farIcon is not null).ToList();
            var trackerPaths = trackers.Select(r => OtFile.Key(TrackerTypes[r]) + ".ot").ToList();
            var missing = new[] { MonsterFile, CharacterFile, markerPath }.Concat(trackerPaths)
                .FirstOrDefault(path => GameTree.FindFile(root, path) is null);
            if (missing is not null)
                _notes.Add($"monsters by rarity: no {missing}, nothing changed");
            else
            {
                _notes.Add("monsters by rarity: "
                           + string.Join(", ", trackers.Where(r => rarityIcons[r] is not null).Select(r => $"{Rarities[r]} {rarityIcons[r]}"))
                           + (farIcon is null ? "" : $"; distant {farIcon}"));
                var monsterScript = MonsterScript(markerType, farIcon, beastStats);
                plan.Add(GameTree.FindFile(root, MonsterFile)!, Utf16.Edit(text => AddClientScript(text, monsterScript)));
                monsterScriptAdded = true;
                var characterScript = CharacterScript(trackers);
                plan.Add(GameTree.FindFile(root, CharacterFile)!, Utf16.Edit(text => AddClientScript(text, characterScript)));
                for (var i = 0; i < trackers.Count; i++)
                {
                    var script = TrackerScript(markerType, trackers[i], rarityIcons[trackers[i]], farIcon);
                    plan.Add(GameTree.FindFile(root, trackerPaths[i])!, Utf16.Edit(text => AddClientScript(text, script)));
                }
            }
        }

        if (on.Contains("bosses") && hasIconStat && PickedIcon("bosses") is { } bossIcon)
        {
            // set_ replaces the inherited value instead of adding to it (the game writes 3729 such lines in PoE 1).
            var line = $"set_monster_minimap_icon = {iconRows[bossIcon] + 1}";
            _notes.Add($"bosses: {line} ({bossIcon})");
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
                    : AddStat(text, line) ?? (blockKeepsOrder ? AddStatsBlock(text, line) : null)));
            }
        }

        // League objects and beasts (MonsterIcons.Objects.cs).
        if (Objects.Any(o => on.Contains(o.Id)))
        {
            if (GameTree.FindFile(root, markerPath) is null)
                _notes.Add($"objects: no {markerType}, nothing changed");
            else if (CollectObjects(root, plan, on, markerType, PickedIcon) && !monsterScriptAdded
                     && hasIconStat && GameTree.FindFile(root, MonsterFile) is { } monsterFile)
            {
                // A beast's marker is moved and deleted by the monster script.
                var beastMoves = MonsterScript(markerType, null, beastStats);
                plan.Add(monsterFile, Utf16.Edit(text => AddClientScript(text, beastMoves)));
            }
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

    /// <summary>Adds <paramref name="script"/> at the end of the file's client block (a new one when there is none), once.</summary>
    internal static string? AddClientScript(string text, string script) =>
        text.Contains(ScriptMarker, StringComparison.Ordinal) ? null
        : OtFile.AddToBlock(text, "client", script) ?? text + (text.EndsWith('\n') ? "" : "\r\n") + "\r\nclient\r\n{\r\n" + script + "}\r\n";

    /// <summary>Lines of a script, each indented one tab more than written, as the inside of a client block.</summary>
    private static string Script(params string[] lines) =>
        string.Concat(lines.Select(l => "\t" + l + "\r\n"));

    /// <summary>
    /// monster.ot: marks monsters that get no marker, moves a monster's marker along with it and deletes the marker
    /// when the monster dies or goes away. The marker itself is made by a tracker (<see cref="TrackerScript"/>).
    /// </summary>
    /// <remarks>
    /// No marker for monsters with an owner (minions, the player's included), the league masters, and monsters that
    /// already have an icon through monster_minimap_icon (bosses with the Bosses switch, Legion and rogue exile
    /// rewards). The marker moves with events, as in PoeSmoother: a timer runs only while the monster walks. Everything
    /// goes inside client { }, whose components the client never reads from the network, so the component order of
    /// monsters stays the same.
    /// </remarks>
    /// <param name="farIcon">
    /// The distant icon: when not null, every monster that gets a marker gets it (a copy of <paramref name="markerType"/>)
    /// as soon as the client makes the monster, with this icon until a tracker reaches it.
    /// </param>
    /// <param name="skipStats">
    /// More stats that give a monster an icon from the game: a monster with any of them other than 0 gets no marker
    /// (the Bestiary beasts' is_bestiary_red_beast and is_bestiary_yellow_beast, when the game has them).
    /// </param>
    internal static string MonsterScript(string markerType, string? farIcon, IReadOnlyList<string>? skipStats = null) => Script([
        ScriptMarker,
        "BaseEvents",
        "{",
        "\ton_construction_complete = {",
        "\t\tIfExists( this.owner, () { this.poeredux_skip = 1; } );",
        "\t\tIfTypeContains( 'Masters', () { this.poeredux_skip = 1; }, () {} );",
        "\t\tIfStat( monster_minimap_icon, 0, {}, { this.poeredux_skip = 1; } );",
        .. (skipStats ?? []).Select(stat => $"\t\tIfStat( {stat}, 0, {{}}, {{ this.poeredux_skip = 1; }} );"),
        "\t\tIfExists( this.poeredux_skip, {}, () { this.poeredux_monster = 1; } );",
        // Made only for a living monster. Making it for sleeping ones too (and again on on_wake) did not show PoE 2
        // monsters outside the minimap's radius either (4 Dec 2026).
        .. (farIcon is null ? Array.Empty<string>() : new[] { "\t\tIfExists( this.poeredux_monster, () { IfAlive( { Call( poeredux_icon_far ); } ); } );" }),
        "\t}",
        "\ton_delete = { Call( poeredux_icon_clear ); }",
        "}",
        "Life",
        "{",
        "\ton_death = { Call( poeredux_icon_clear ); }",
        // A beast's marker is made without asking whether the beast is alive (it may still be emerging); a corpse loses it.
        "\ton_spawned_dead = { Call( poeredux_icon_clear ); }",
        "}",
        "StateMachine",
        "{",
        "\tdefine_state = \"poeredux_icon_moving\"",
        "\tdefine_state = \"poeredux_icon_follow\"",
        "\ton_timer_poeredux_icon_follow = {",
        "\t\tIfState( poeredux_icon_moving, 1, () {",
        "\t\t\tIfExists( this.poeredux_icon, () {",
        "\t\t\t\tthis.poeredux_icon.SetLocation( this.GetLocation(), 1 );",
        $"\t\t\t\tStartStateTimer( poeredux_icon_follow, {FollowTick} );",
        "\t\t\t} );",
        "\t\t} );",
        "\t}",
        "}",
        "Positioned",
        "{",
        "\ton_position_set = { Call( poeredux_icon_move ); }",
        "\ton_movement_started = {",
        "\t\tSetStateTo( poeredux_icon_moving, 1 );",
        "\t\tIfExists( this.poeredux_icon, () {",
        "\t\t\tthis.poeredux_icon.SetLocation( this.GetLocation(), 1 );",
        $"\t\t\tStartStateTimer( poeredux_icon_follow, {FollowTick} );",
        "\t\t} );",
        "\t}",
        "\ton_movement_finished = {",
        "\t\tCall( poeredux_icon_move );",
        "\t\tSetStateTo( poeredux_icon_moving, 0 );",
        "\t}",
        "}",
        "Functions",
        "{",
        "\tpoeredux_icon_move = { IfExists( this.poeredux_icon, () { this.poeredux_icon.SetLocation( this.GetLocation(), 1 ); } ); }",
        .. (farIcon is null ? Array.Empty<string>() : new[]
        {
            "\tpoeredux_icon_far = {",
            "\t\tIfExists( this.poeredux_icon, {}, () {",
            $"\t\t\tthis.poeredux_icon = SpawnObject( '{markerType}' );",
            "\t\t\tthis.poeredux_icon.SetLocation( this.GetLocation(), 1 );",
            $"\t\t\tthis.poeredux_icon.SetMinimapIcon( {farIcon} );",
            "\t\t} );",
            "\t}",
        }),
        "\tpoeredux_icon_clear = {",
        "\t\tIfExists( this.poeredux_icon, () {",
        "\t\t\tthis.poeredux_icon.HideMinimapIcon();",
        "\t\t\tthis.poeredux_icon.Delete();",
        "\t\t\tthis.poeredux_icon = null;",
        "\t\t} );",
        "\t}",
        "}"]);

    private static int Mask(int rarity) => 1 << rarity;

    /// <summary>
    /// character.ot: the local player makes one tracker per picked rarity (a copy of <see cref="TrackerTypes"/>) and
    /// keeps the trackers at its own position.
    /// </summary>
    internal static string CharacterScript(IReadOnlyList<int> rarities)
    {
        var lines = new List<string>
        {
            ScriptMarker,
            "StateMachine",
            "{",
            "\tdefine_state = \"poeredux_trackers_follow\"",
            "\ton_timer_poeredux_trackers_follow = {",
        };
        lines.AddRange(rarities.Select(r =>
            $"\t\tIfExists( this.poeredux_tracker_{Mask(r)}, () {{ this.poeredux_tracker_{Mask(r)}.SetLocation( this.GetLocation(), 1 ); }} );"));
        lines.AddRange(
        [
            $"\t\tStartStateTimer( poeredux_trackers_follow, {TrackerTick} );",
            "\t}",
            "}",
            "BaseEvents",
            "{",
            "\ton_construction_complete = {",
            "\t\tlocal me = this;",
            "\t\tDelay( 1.0, { If( IsLocalPlayer( me ), () { Call( poeredux_trackers_create ); } ); } );",
            "\t}",
            "}",
            "Functions",
            "{",
            "\tpoeredux_trackers_create = {",
        ]);
        foreach (var r in rarities)
        {
            lines.AddRange(
            [
                $"\t\tIfExists( this.poeredux_tracker_{Mask(r)}, {{}}, () {{",
                $"\t\t\tthis.poeredux_tracker_{Mask(r)} = SpawnObject( '{TrackerTypes[r]}' );",
                $"\t\t\tthis.poeredux_tracker_{Mask(r)}.SetLocation( this.GetLocation(), 1 );",
                "\t\t} );",
            ]);
        }
        lines.AddRange(
        [
            $"\t\tStartStateTimer( poeredux_trackers_follow, {TrackerTick} );",
            "\t}",
            "}",
        ]);
        return Script([.. lines]);
    }

    /// <summary>
    /// The tracker type of <paramref name="rarity"/>: runs the game's EnemiesNearbyTracker with the rarity's
    /// RarityMask, gives each living monster of the rarity that comes in range a marker (a copy of
    /// <paramref name="markerType"/>) with <paramref name="icon"/> and takes it away when the monster leaves the range
    /// or dies.
    /// </summary>
    /// <remarks>
    /// The rarity check is the game's own: its Orchid Spider pet uses EnemiesNearbyTracker with "RarityMask from CE"
    /// (1 normal, 2 magic, 4 rare, 8 unique), and PoeSmoother finds monsters by rarity the same way, with tracker
    /// types of its own added to the game. Here the trackers are existing types, so no file is added. The task starts
    /// in on_construction_complete with numbers written out, as in PoeSmoother.
    /// </remarks>
    /// <param name="icon">The rarity's icon, or null for a rarity that is off: its tracker only hides distant icons.</param>
    /// <param name="farIcon">The distant icon, given back to a living monster that leaves the range; null when off.</param>
    internal static string TrackerScript(string markerType, int rarity, string? icon, string? farIcon)
    {
        var lines = new List<string>
        {
            ScriptMarker,
            "BaseEvents",
            "{",
            "\ton_construction_complete = {",
            $"\t\tAddNamedTask( EnemiesNearbyTracker, {TrackerInnerRange}, {TrackerOuterRange}, {Mask(rarity)}, 1, {TrackerInterval} );",
            "\t}",
            "}",
            "Functions",
            "{",
            "\ton_enemy_entered_range = {",
            "\t\tlocal enemy = target;",
            // A beast's marker (Bestiary beasts) keeps its own icon.
            "\t\tIfExists( enemy.poeredux_special, {}, () {",
        };
        if (icon is null)
            lines.Add("\t\tIfExists( enemy.poeredux_icon, () { enemy.poeredux_icon.HideMinimapIcon(); } );");
        else
            lines.AddRange(
            [
                "\t\tIfExists( enemy.poeredux_monster, () {",
                "\t\t\tIfExists( enemy.poeredux_icon, () {",
                "\t\t\t\tenemy.poeredux_icon.SetLocation( enemy.GetLocation(), 1 );",
                "\t\t\t}, () {",
                $"\t\t\t\tenemy.poeredux_icon = SpawnObject( '{markerType}' );",
                "\t\t\t\tenemy.poeredux_icon.SetLocation( enemy.GetLocation(), 1 );",
                "\t\t\t} );",
                $"\t\t\tenemy.poeredux_icon.SetMinimapIcon( {icon} );",
                "\t\t\tenemy.poeredux_icon.ShowMinimapIcon();",
                "\t\t} );",
            ]);
        lines.AddRange(
        [
            "\t\t} );",
            "\t}",
            "\ton_enemy_exited_range = {",
            "\t\tlocal enemy = target;",
            "\t\tIfExists( enemy.poeredux_special, {}, () {",
            "\t\tIfExists( enemy.poeredux_icon, () {",
        ]);
        if (farIcon is null)
            lines.AddRange(
            [
                "\t\t\tenemy.poeredux_icon.HideMinimapIcon();",
                "\t\t\tenemy.poeredux_icon.Delete();",
                "\t\t\tenemy.poeredux_icon = null;",
            ]);
        else
            lines.AddRange(
            [
                "\t\t\tIf( enemy.IsAlive(), () {",
                icon is null ? "\t\t\t\tenemy.poeredux_icon.ShowMinimapIcon();" : $"\t\t\t\tenemy.poeredux_icon.SetMinimapIcon( {farIcon} );",
                "\t\t\t}, () {",
                "\t\t\t\tenemy.poeredux_icon.HideMinimapIcon();",
                "\t\t\t\tenemy.poeredux_icon.Delete();",
                "\t\t\t\tenemy.poeredux_icon = null;",
                "\t\t\t} );",
            ]);
        lines.AddRange(
        [
            "\t\t} );",
            "\t\t} );",
            "\t}",
            "}",
        ]);
        return Script([.. lines]);
    }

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
