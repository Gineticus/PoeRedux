using LibBundle3.Nodes;
using PoeRedux.Helpers;
using PoeRedux.Models;
using PoeRedux.Services;
using System.Text.RegularExpressions;

namespace PoeRedux.Patches;

/// <summary>
/// Icons for objects that are not monsters by rarity: league beasts, chests and other league objects, each with a
/// switch and an icon of its own. The objects, the events that end each icon and the default icons follow
/// PoeSmoother, which marks the same objects with files of its own; here the markers are copies of the existing
/// marker type, so no file is added.
/// </summary>
public sealed partial class MonsterIcons
{
    /// <summary>How an object shows its icon.</summary>
    internal enum ObjectKind
    {
        /// <summary>A marker made on the client, as for monsters by rarity.</summary>
        Marker,
        /// <summary>A monster: a marker kept in poeredux_icon, which monster.ot moves and deletes.</summary>
        Beast,
    }

    /// <param name="Id">The switch.</param>
    /// <param name="Section">The heading the switch is listed under.</param>
    /// <param name="Files">The object types that get the icon; a file the game does not have is skipped.</param>
    /// <param name="OpenState">A state that is 1 once the object is used up: no marker for it then.</param>
    /// <param name="Ends">Events after which the object needs no icon, as "Component.event".</param>
    /// <param name="EndFiles">Files that hold the events of <paramref name="Ends"/>, when not <paramref name="Files"/>.</param>
    /// <param name="BaseLooks">
    /// Objects of the base type in <paramref name="EndFiles"/> that also get the icon, told by their animated object
    /// (the Azmeri wisps of every size are AzmeriResourceBase with a wisp_*.ao).
    /// </param>
    internal sealed record ObjectItem(
        string Id, string Name, string Section, ObjectKind Kind, bool InPoe2, string DefaultIcon, string[] Files,
        string? OpenState = null, string[]? Ends = null, string[]? EndFiles = null, string[]? BaseLooks = null);

    public const string MonstersSection = "Monsters";
    private const string BeastsSection = "Bestiary beasts";
    private const string ChestsSection = "Chests";
    private const string AzmeriSection = "Azmeri";

    private static ObjectItem Beast(string id, string name, params string[] files) =>
        new("beast_" + id, name, BeastsSection, ObjectKind.Beast, InPoe2: false, "BlightBoss", files);

    private static readonly string[] AzmeriUsedUp = ["Transitionable.on_transition", "Transitionable.create_transitioned"];
    private static readonly string[] AzmeriActivated = ["StateMachine.on_or_create_state_activated_1", .. AzmeriUsedUp];
    private const string AzmeriResourceBase = "metadata/miscellaneousobjects/azmeri/azmeriresourcebase.ot";

    private static ObjectItem Azmeri(string id, string name, string icon, string[] ends, params string[] files) =>
        new("azmeri_" + id, name, AzmeriSection, ObjectKind.Marker, InPoe2: false, icon,
            files.Select(f => $"metadata/miscellaneousobjects/azmeri/{f}.ot").ToArray(), Ends: ends);

    /// <summary>
    /// The wisps of one kind: the piles out in the open are AzmeriResourceBase itself, small to big by their animated
    /// object (PoeSmoother marks only the big ones), and the feature rooms' dust is AzmeriResource{kind}*.
    /// </summary>
    private static ObjectItem Wisp(string id, string name, string icon, string kind, string look) =>
        new("azmeri_" + id, name, AzmeriSection, ObjectKind.Marker, InPoe2: false, icon,
            new[] { "", "high", "low" }.Select(level => $"metadata/miscellaneousobjects/azmeri/azmeriresource{kind}{level}.ot").ToArray(),
            Ends: ["Transitionable.on_transition"], EndFiles: [AzmeriResourceBase],
            BaseLooks: new[] { "", "_sml", "_med", "_big" }
                .Select(size => $"Metadata/Effects/Spells/monsters_effects/League_Azmeri/resources/wisp_doodads/wisp_{look}{size}.ao").ToArray());

    /// <summary>Every object, in the order of their switches. Checked against PoeSmoother on 4 Dec 2026.</summary>
    internal static readonly ObjectItem[] ObjectItems =
    [
        Beast("black_morrigan", "Black Morrigan", "metadata/monsters/leagueazmeri/gullgoliath/gullgoliathbeast.ot"),
        Beast("wild_chimeral", "Wild Chimeral", "metadata/monsters/leaguebestiary/reptiles/chimeraspiritbestiary.ot"),
        Beast("craicic_croaker", "Craicic Croaker", "metadata/monsters/leaguebestiary/amphibians/gemfrogbestiary.ot"),
        Beast("craicic_spider_crab", "Craicic Spider Crab", "metadata/monsters/leaguebestiary/crustaceans/crabspiderbestiary.ot"),
        Beast("farric_ape", "Farric Ape", "metadata/monsters/leaguebestiary/primates/bloodmonkeybestiary.ot"),
        Beast("farric_tiger_alpha", "Farric Tiger Alpha",
            "metadata/monsters/leaguebestiary/cats/tigerrare.ot", "metadata/monsters/leaguebestiary/cats/tigerrarestandalone.ot"),
        Beast("fenumal_hybrid_arachnid", "Fenumal Hybrid Arachnid", "metadata/monsters/leaguebestiary/arachnids/spiderplatedbestiary.ot"),
        Beast("fenumal_plagued_arachnid", "Fenumal Plagued Arachnid", "metadata/monsters/leaguebestiary/arachnids/spiderplaguebestiary.ot"),
        Beast("infested_ursa", "Infested Ursa",
            "metadata/monsters/leaguebestiary/ursas/dropbearbestiary.ot",
            "metadata/monsters/dropbear/dropbearcausticgroundondeath.ot",
            "metadata/monsters/dropbear/dropbearnoambushcausticgroundondeath.ot",
            "metadata/monsters/dropbear/dropbearparasite/dropbearnoambushparasiteondeath.ot",
            "metadata/monsters/dropbear/dropbearparasite/dropbearspawnparasiteondeath.ot"),
        Beast("saqawine_rhex", "Saqawine Rhex", "metadata/monsters/leaguebestiary/avians/marakethbirdbestiary.ot"),
        Beast("primal_crushclaw", "Primal Crushclaw",
            "metadata/monsters/leagueharvest/blue/nessacrab.ot", "metadata/monsters/leagueharvest/blue/nessacrabmemoryline.ot"),
        Beast("primal_cystcaller", "Primal Cystcaller",
            "metadata/monsters/leagueharvest/blue/goatman.ot", "metadata/monsters/leagueharvest/blue/goatmanmemoryline.ot"),
        Beast("primal_rhex_matriarch", "Primal Rhex Matriarch",
            "metadata/monsters/leagueharvest/blue/rhexlarge.ot", "metadata/monsters/leagueharvest/blue/rhexlargememoryline.ot"),
        Beast("vivid_abberarach", "Vivid Abberarach",
            "metadata/monsters/leagueharvest/green/platedscorpion.ot", "metadata/monsters/leagueharvest/green/platedscorpionmemoryline.ot"),
        Beast("vivid_vulture", "Vivid Vulture",
            "metadata/monsters/leagueharvest/green/vultureparasite.ot", "metadata/monsters/leagueharvest/green/vultureparasitememoryline.ot"),
        Beast("vivid_watcher", "Vivid Watcher",
            "metadata/monsters/leagueharvest/green/squid.ot", "metadata/monsters/leagueharvest/green/squidmemoryline.ot"),
        Beast("wild_brambleback", "Wild Brambleback",
            "metadata/monsters/leagueharvest/red/bramblehulk.ot", "metadata/monsters/leagueharvest/red/bramblehulkmemoryline.ot"),
        Beast("wild_bristle_matron", "Wild Bristle Matron",
            "metadata/monsters/leagueharvest/red/beasttier3.ot", "metadata/monsters/leagueharvest/red/beasttier3memoryline.ot"),
        Beast("wild_hellion_alpha", "Wild Hellion Alpha",
            "metadata/monsters/leagueharvest/red/helliontier3.ot", "metadata/monsters/leagueharvest/red/helliontier3memoryline.ot"),
        Beast("war_hound", "War Hound",
            "metadata/monsters/leagueharvest/red/hound.ot", "metadata/monsters/leagueharvest/red/houndmemoryline.ot"),

        new("breach", "Breach chests", ChestsSection, ObjectKind.Marker, InPoe2: true, "RewardChestBreach",
            ["metadata/chests/breach/brequelchestbase.ot"],
            OpenState: "open", Ends: ["StateMachine.on_or_create_state_open_1", "Chest.on_open"]),
        new("delve", "Delve chests", ChestsSection, ObjectKind.Marker, InPoe2: false, "RewardChestFossil",
            ["metadata/chests/delvechests/delvechestbase.ot"],
            OpenState: "delve_chest_open",
            Ends: ["StateMachine.on_or_create_state_delve_chest_open_1", "Transitionable.on_transition", "Chest.on_open"]),

        Azmeri("altar", "Altars", "IncursionCraftingBenchSacrifice", AzmeriActivated, "azmerialtarbase"),
        Azmeri("buff_effigy", "Buff effigies", "DescensionShrine", AzmeriActivated, "azmeribuffeffigy"),
        Azmeri("dust_converter", "Dust converters", "HarvestHorticraftingStation", AzmeriActivated, "azmeridustconverter"),
        Azmeri("flask_refill", "Flask refills", "FlaskFountainFull", AzmeriUsedUp, "azmeriflaskrefill"),
        Azmeri("fuel_resupply", "Fuel resupplies", "MemoryTear", AzmeriUsedUp, "azmerifuelresupply"),
        Azmeri("light_bomb", "Light bombs", "MemoryTear", AzmeriUsedUp, "azmerilightbomb"),
        Wisp("primalist", "Primal wisps", "LootFilterSmallCyanStar", "primalist", "primal"),
        Wisp("voodoo", "Vodoo wisps", "LootFilterSmallPurpleStar", "voodoo", "vodoo"),
        Wisp("warden", "Warden wisps", "LootFilterSmallYellowStar", "warden", "warden"),
    ];

    /// <summary>The objects of this game.</summary>
    private IEnumerable<ObjectItem> Objects => ObjectItems.Where(o => game == PoeGame.PoE1 || o.InPoe2);

    /// <summary>The heading a switch is listed under in the settings.</summary>
    public string SectionOf(string switchId) =>
        ObjectItems.FirstOrDefault(o => o.Id == switchId)?.Section ?? MonstersSection;

    /// <summary>
    /// Plans the objects that are on. <paramref name="iconOf"/> gives the icon to show, or null when the game has
    /// neither the picked icon nor the default.
    /// </summary>
    /// <returns>True when a beast is on, which needs the monster script for its marker.</returns>
    private bool CollectObjects(DirectoryNode root, PatchPlan plan, ISet<string> on, string markerType,
        Func<string, string?> iconOf)
    {
        var beasts = false;
        // Base types whose own objects get icons by their animated object, with the looks and icon of each item.
        var baseLooks = new Dictionary<string, List<(string[] Looks, string Icon)>>(StringComparer.Ordinal);
        foreach (var item in Objects.Where(o => on.Contains(o.Id)))
        {
            if (iconOf(item.Id) is not { } icon)
                continue;
            var files = item.Files.Select(path => GameTree.FindFile(root, path)).OfType<FileNode>().ToList();
            if (files.Count == 0)
            {
                _notes.Add($"{item.Id}: none of its files, nothing changed");
                continue;
            }
            _notes.Add($"{item.Id}: {icon} on {files.Count} object types");
            var ends = item.Ends ?? [];
            var endsElsewhere = item.EndFiles is not null;
            if (item.BaseLooks is not null)
            {
                foreach (var path in item.EndFiles ?? [])
                    (baseLooks.TryGetValue(path, out var list) ? list : baseLooks[path] = []).Add((item.BaseLooks, icon));
            }
            if (endsElsewhere)
            {
                foreach (var file in item.EndFiles!.Select(path => GameTree.FindFile(root, path)).OfType<FileNode>())
                    plan.Add(file, Utf16.Edit(text => AddToHandlers(text, ends, ObjectEndBody).Text is var changed && changed != text ? changed : null));
            }
            foreach (var file in files)
            {
                switch (item.Kind)
                {
                    case ObjectKind.Beast:
                        beasts = true;
                        var beast = BeastScript(markerType, icon);
                        plan.Add(file, Utf16.Edit(text => AddClientBlock(text, beast)));
                        break;
                    default:
                        plan.Add(file, Utf16.Edit(text =>
                        {
                            if (text.Contains(ScriptMarker, StringComparison.Ordinal))
                                return null;
                            var (withEnds, left) = endsElsewhere ? (text, new List<string>()) : AddToHandlers(text, ends, ObjectEndBody);
                            return AddClientBlock(withEnds, ObjectScript(markerType, icon, item.OpenState, left));
                        }));
                        break;
                }
            }
        }
        foreach (var (path, looks) in baseLooks)
        {
            if (GameTree.FindFile(root, path) is not { } file)
                continue;
            var script = BaseLooksScript(markerType, looks);
            plan.Add(file, Utf16.Edit(text => AddClientBlock(text, script)));
        }
        return beasts;
    }

    /// <summary>
    /// A base type's own objects: the one whose animated object is among an item's looks gets that item's marker, made
    /// when the client makes it; its end events and on_delete delete the marker, as for every static object.
    /// </summary>
    internal static string BaseLooksScript(string markerType, IReadOnlyList<(string[] Looks, string Icon)> looks)
    {
        var lines = new List<string> { ScriptMarker, "BaseEvents", "{", "\ton_construction_complete = {" };
        for (var i = 0; i < looks.Count; i++)
            lines.AddRange(looks[i].Looks.Select(look => $"\t\tIfAnimatedObject( '{look}', {{ Call( poeredux_look_show_{i} ); }}, {{}} );"));
        lines.AddRange(["\t}", $"\ton_delete = {{ {ObjectEndBody} }}", "}", "Functions", "{"]);
        for (var i = 0; i < looks.Count; i++)
        {
            lines.AddRange(
            [
                $"\tpoeredux_look_show_{i} = {{",
                "\t\tIfExists( this.poeredux_object_done, {}, () { IfExists( this.poeredux_object_icon, {}, () {",
                $"\t\t\tthis.poeredux_object_icon = SpawnObject( '{markerType}' );",
                "\t\t\tthis.poeredux_object_icon.SetLocation( this.GetLocation(), 1 );",
                $"\t\t\tthis.poeredux_object_icon.SetMinimapIcon( {looks[i].Icon} );",
                "\t\t\tthis.poeredux_object_icon.ShowMinimapIcon();",
                "\t\t} ); } );",
                "\t}",
            ]);
        }
        lines.Add("}");
        return Script([.. lines]);
    }

    /// <summary>
    /// Adds <paramref name="script"/> as a client block of its own at the end of the file, once. A block of its own
    /// keeps the game's handlers as they are; PoeSmoother adds several client blocks to one file the same way.
    /// </summary>
    internal static string? AddClientBlock(string text, string script) =>
        text.Contains(ScriptMarker, StringComparison.Ordinal) ? null
        : text + (text.EndsWith('\n') ? "" : "\r\n") + "\r\nclient\r\n{\r\n" + script + "}\r\n";

    /// <summary>
    /// What an object's end events run: its marker is deleted and not made again. Written out rather than called, so
    /// that it also works in a base type whose children have the marker (the Azmeri wisps).
    /// </summary>
    private const string ObjectEndBody =
        "IfExists( this.poeredux_object_icon, () { this.poeredux_object_icon.HideMinimapIcon(); this.poeredux_object_icon.Delete(); this.poeredux_object_icon = null; } ); this.poeredux_object_done = 1;";

    /// <summary>
    /// Puts <paramref name="body"/> at the start of each handler of <paramref name="ends"/> that the file already has,
    /// in a client block or a top-level one, as PoeSmoother does, so that a second handler of the same name cannot
    /// replace the game's. A handler that already runs the body is left as it is. Returns the file and the ends it
    /// has no handler for.
    /// </summary>
    internal static (string Text, List<string> Left) AddToHandlers(string text, IReadOnlyList<string> ends, string body)
    {
        var left = new List<string>();
        foreach (var end in ends)
        {
            var name = end.Split('.')[1];
            var hit = new Regex($@"(?<![\w]){Regex.Escape(name)}\s*=\s*\{{").Match(text);
            if (!hit.Success)
                left.Add(end);
            else if (string.CompareOrdinal(text, hit.Index + hit.Length + 1, body, 0, body.Length) != 0)
                text = text.Insert(hit.Index + hit.Length, $" {body}");
        }
        return (text, left);
    }

    /// <summary>Handlers that run <paramref name="body"/> after each of <paramref name="ends"/>, by component.</summary>
    private static IEnumerable<string> EndHandlers(IEnumerable<string> ends, string body) =>
        ends.Select(e => e.Split('.'))
            .GroupBy(e => e[0])
            .SelectMany(g => new[] { g.Key, "{" }
                .Concat(g.Select(e => $"\t{e[1]} = {{ {body} }}"))
                .Append("}"));

    /// <summary>
    /// A static object's marker: made when the client makes the object (unless <paramref name="openState"/> says it
    /// is used up) and deleted after any of <paramref name="ends"/> or when the object goes away.
    /// </summary>
    internal static string ObjectScript(string markerType, string icon, string? openState, IReadOnlyList<string> ends) => Script(
    [
        ScriptMarker,
        "BaseEvents",
        "{",
        openState is null
            ? "\ton_construction_complete = { Call( poeredux_object_show ); }"
            : $"\ton_construction_complete = {{ IfState( {openState}, 1, () {{}}, () {{ Call( poeredux_object_show ); }} ); }}",
        $"\ton_delete = {{ {ObjectEndBody} }}",
        "}",
        .. EndHandlers(ends, ObjectEndBody),
        "Functions",
        "{",
        "\tpoeredux_object_show = {",
        "\t\tIfExists( this.poeredux_object_done, {}, () { IfExists( this.poeredux_object_icon, {}, () {",
        $"\t\t\tthis.poeredux_object_icon = SpawnObject( '{markerType}' );",
        "\t\t\tthis.poeredux_object_icon.SetLocation( this.GetLocation(), 1 );",
        $"\t\t\tthis.poeredux_object_icon.SetMinimapIcon( {icon} );",
        "\t\t\tthis.poeredux_object_icon.ShowMinimapIcon();",
        "\t\t} ); } );",
        "\t}",
        "}",
    ]);

    /// <summary>
    /// A beast's marker, kept in poeredux_icon so that monster.ot's script moves it and deletes it on death.
    /// poeredux_special keeps the rarity trackers from changing or hiding it. The game's own beast icon stays: a try
    /// that called HideMinimapIcon() on the beast, as the game's bosses do, kept the game's icon and lost the marker
    /// (4 Dec 2026).
    /// </summary>
    /// <remarks>
    /// Made without asking whether the beast is alive: beasts emerge from the ground after the client makes them, and
    /// a first version that asked (IfAlive) showed no icon in game (4 Dec 2026). As in PoeSmoother, the marker is made
    /// again when the beast wakes; monster.ot deletes it on death and for a beast that appears as a corpse.
    /// </remarks>
    internal static string BeastScript(string markerType, string icon)
    {
        string[] show =
        [
            "\t\tthis.poeredux_special = 1;",
            "\t\tIfExists( this.poeredux_icon, () {}, () {",
            $"\t\t\tthis.poeredux_icon = SpawnObject( '{markerType}' );",
            "\t\t} );",
            "\t\tthis.poeredux_icon.SetLocation( this.GetLocation(), 1 );",
            $"\t\tthis.poeredux_icon.SetMinimapIcon( {icon} );",
            "\t\tthis.poeredux_icon.ShowMinimapIcon();",
        ];
        return Script(
        [
            ScriptMarker,
            "BaseEvents",
            "{",
            "\ton_construction_complete = {",
            .. show,
            "\t}",
            "\ton_wake = {",
            "\t\tIfDead( {}, {",
            .. show.Select(line => "\t" + line),
            "\t\t} );",
            "\t}",
            "}",
        ]);
    }
}
