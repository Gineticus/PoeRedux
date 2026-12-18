using System.Text;
using System.Text.RegularExpressions;
using PoeRedux.Data;
using PoeRedux.Models;
using PoeRedux.Services;

namespace PoeRedux.Patches.ModColors;

/// <summary>
/// One mod line Color Mods can recolor: a description block of the game's stat description files.
/// </summary>
/// <param name="Key">First stat id of the block; the patch matches blocks on it.</param>
/// <param name="Text">The English text with # for numbers.</param>
/// <param name="Category">Monsters, Players, Area, Rewards, Strongbox, Expedition or Altar.</param>
public sealed record ModLine(string Key, string Text, string Category);

internal static class ModLineCatalog
{
    public static IReadOnlyList<ModLine> Read(string path, PoeGame game) =>
        GameIndex.ReadOnly(path, index => Load(index, game));

    private static IReadOnlyList<ModLine> Load(LibBundle3.Index index, PoeGame game)
    {
        var layout = ModsLayout.For(game);

        var mods = new Dat64(index.ReadRequired(layout.TablePath("mods")));
        var stats = new Dat64(index.ReadRequired(layout.TablePath("stats")));
        var statIds = Enumerable.Range(0, stats.RowCount).Select(i => stats.String(i, 0)).ToArray();
        var rows = layout.Scan(mods, statIds);

        // Resolve known files and includes by hash. Parsing the entire index takes several seconds.
        var csd = new Dictionary<string, StatDescriptionFile>(StringComparer.Ordinal);
        StatDescriptionFile? DescriptionFile(string path)
        {
            if (csd.TryGetValue(path, out var cached))
                return cached;
            if (!index.TryGetFile(path, out var file))
                return null;
            return csd[path] = StatDescriptionFile.Parse(Encoding.Unicode.GetString(file.Read().Span).TrimStart('\uFEFF'));
        }

        // A description file and the files it includes, in the order the game resolves them.
        List<StatDescriptionFile> Chain(string name)
        {
            var files = new List<StatDescriptionFile>();
            void Follow(string path)
            {
                path = path.ToLowerInvariant();
                if (DescriptionFile(path) is not { } file || files.Contains(file))
                    return;
                files.Add(file);
                foreach (var include in file.Includes)
                    Follow(include);
            }
            Follow(layout.StatDescriptionDir + name);
            return files;
        }
        var chain = Chain("map_stat_descriptions.csd");
        if (chain.Count == 0)
            throw new InvalidDataException("Map stat descriptions are missing.");

        // Keep the first description in include order, including explicit no_description entries.
        Dictionary<string, StatDescription?> Lookup(IEnumerable<StatDescriptionFile> files)
        {
            var result = new Dictionary<string, StatDescription?>(StringComparer.Ordinal);
            foreach (var file in files)
            {
                foreach (var description in file.Descriptions)
                    foreach (var stat in description.Stats)
                        result.TryAdd(stat, description);
                foreach (var stat in file.Hidden)
                    result.TryAdd(stat, null);
            }
            return result;
        }
        var maps = Lookup(chain);

        var lines = new Dictionary<string, Line>(StringComparer.Ordinal);
        var defaults = ModColorDefaults.For(game).ToDictionary(d => d.Key, StringComparer.Ordinal);

        // A shared description takes its numbers from the first source that provides it.
        // MapSupporter and altar rolls can otherwise change the variant shown for a map.
        void AddLines(List<int> source, Dictionary<string, StatDescription?> lookup, bool altar = false)
        {
            var added = new Dictionary<string, Line>(StringComparer.Ordinal);
            foreach (var row in source)
            {
                foreach (var (stat, min, max) in layout.Stats(mods, row))
                {
                    var id = statIds[stat];
                    if (lookup.GetValueOrDefault(id) is not { } d || lines.ContainsKey(d.Key))
                        continue;
                    if (!added.TryGetValue(d.Key, out var line))
                    {
                        // Recoloring a shared altar description would also recolor gear.
                        if (altar && !defaults.ContainsKey(d.Key) && d.Stats.Any(rows.ItemStats.Contains))
                            continue;
                        added[d.Key] = line = new Line(d, altar ? "Altar" : Category(d));
                    }
                    line.Observe(id, min, max);
                }
            }
            foreach (var pair in added)
                lines.Add(pair.Key, pair.Value);
        }

        AddLines(rows.Affixes, maps);
        AddLines(rows.Supporters, maps);
        if (game == PoeGame.PoE1)
        {
            var altars = Chain("primordial_altar_stat_descriptions.csd");
            if (altars.Count == 0)
                throw new InvalidDataException("Altar stat descriptions are missing.");
            AddLines(rows.Altars, Lookup(altars), altar: true);
        }

        // Some defaults (e.g. strongboxes) only occur outside the map files.
        DescriptionFile(layout.StatDescriptionDir + "atlas_stat_descriptions.csd");
        if (game == PoeGame.PoE2)
        {
            DescriptionFile(layout.StatDescriptionDir + "tablet_stat_descriptions.csd");
            DescriptionFile(layout.StatDescriptionDir + "endgame_map_stat_descriptions.csd");
        }
        else
            DescriptionFile(layout.StatDescriptionDir + "chest_stat_descriptions.csd");
        DescriptionFile(layout.StatDescriptionDir + "expedition_relic_stat_descriptions.csd");
        var missing = defaults.Keys.Except(lines.Keys).ToHashSet(StringComparer.Ordinal);
        var extra = new Dictionary<string, Line>(StringComparer.Ordinal);
        void AddDefaults(StatDescriptionFile file)
        {
            foreach (var d in file.Descriptions)
                if (missing.Remove(d.Key))
                    extra.Add(d.Key, new Line(d, defaults[d.Key].Category ?? Category(d)));
        }
        foreach (var file in csd.Values)
            AddDefaults(file);

        // Fall back to the full directory if a game update moves a default to another file.
        if (missing.Count > 0)
        {
            index.ParsePaths();
            foreach (var record in index.Files.Values)
            {
                if (record.Path is not { } path || !path.StartsWith(layout.StatDescriptionDir, StringComparison.Ordinal)
                    || !path.EndsWith(".csd", StringComparison.Ordinal) || csd.ContainsKey(path))
                    continue;
                if (DescriptionFile(path) is { } file)
                    AddDefaults(file);
                if (missing.Count == 0)
                    break;
            }
        }

        if (extra.Count > 0)
            for (var row = 0; row < mods.RowCount; row++)
                foreach (var (stat, min, max) in layout.Stats(mods, row))
                    if (extra.TryGetValue(statIds[stat], out var line))
                        line.Observe(statIds[stat], min, max);

        return lines.Values.Concat(extra.Values).Select(l => new ModLine(l.Key, l.Text, l.Category))
            .OrderBy(l => CategoryOrder(l.Category)).ThenBy(l => l.Text, StringComparer.Ordinal).ToArray();
    }

    private static string Category(StatDescription d)
    {
        var key = d.Key;
        var text = Line.Plain(d.English.FirstOrDefault()?.Text ?? "");
        if (key.Contains("drop", StringComparison.Ordinal) || key.Contains("quantity", StringComparison.Ordinal)
            || key.Contains("rarity", StringComparison.Ordinal) || key.Contains("pack_size", StringComparison.Ordinal)
            || key.Contains("experience", StringComparison.Ordinal) || key.Contains("number_of_", StringComparison.Ordinal)
            || key.Contains("potency", StringComparison.Ordinal) || key.Contains("vaal_vessel", StringComparison.Ordinal))
            return "Rewards";
        if (Regex.IsMatch(text, @"^(Players?\b|\w+ on players\b|[^,]+, Players\b)", RegexOptions.IgnoreCase)
            || text.Contains(" Player ", StringComparison.Ordinal) || key.Contains("_players_gain_", StringComparison.Ordinal))
            return "Players";
        if (text.Contains("Monster", StringComparison.Ordinal) || text.StartsWith("Rare", StringComparison.Ordinal)
            || text.StartsWith("Magic", StringComparison.Ordinal))
            return "Monsters";
        return "Area";
    }

    private static int CategoryOrder(string category) => category switch
    {
        "Monsters" => 0, "Players" => 1, "Area" => 2, "Rewards" => 3,
        "Strongbox" => 4, "Expedition" => 5, "Altar" => 6, _ => 7,
    };
}

/// <summary>Column offsets of Mods.datc64 that the catalog reads, checked against the table before use.</summary>
file sealed record ModsLayout(PoeGame Game, string TableDir, string StatDescriptionDir, int AreaDomain, bool HasSpawnWeights,
    int StatsKey5, int Stat5Min, int StatsKey6, int Stat6Min)
{
    private const int Id = 0;
    private const int Domain = 94;
    private const int GenerationType = 106;
    private const int SpawnWeightTags = 158;
    private const int SpawnWeightValues = 174;
    private const int ItemDomain = 1;
    private const int Poe1AltarDomain = 29;
    private readonly (int Key, int Min)[] _columns =
        [(30, 126), (46, 134), (62, 142), (78, 150), (StatsKey5, Stat5Min), (StatsKey6, Stat6Min)];

    public static ModsLayout For(PoeGame game) => game == PoeGame.PoE2
        ? new(game, "data/balance/", "data/statdescriptions/", 6, false, 302, 294, 406, 398)
        : new(game, "data/", "metadata/statdescriptions/", 5, true, 286, 278, 391, 383);

    public string TablePath(string table) => TableDir + table + ".datc64";

    public IEnumerable<(int Stat, int Min, int Max)> Stats(Dat64 mods, int row)
    {
        foreach (var (key, min) in _columns)
            if (mods.ForeignRow(row, key) is { } stat)
                yield return (stat, mods.Int32(row, min), mods.Int32(row, min + 4));
    }

    // Check table offsets and collect the relevant rows in one pass.
    public (List<int> Affixes, List<int> Supporters, List<int> Altars, HashSet<string> ItemStats)
        Scan(Dat64 mods, string[] statIds)
    {
        if (mods.RowWidth < 420)
            throw new InvalidDataException($"Mods rows are {mods.RowWidth} bytes, expected at least 420.");
        var affixes = new List<int>();
        var supporters = new List<int>();
        var altars = new List<int>();
        var itemStats = new HashSet<string>(StringComparer.Ordinal);
        var areaAffixes = 0;
        for (var row = 0; row < mods.RowCount; row++)
        {
            var domain = mods.Int32(row, Domain);
            var generation = mods.Int32(row, GenerationType);
            if (domain is < 1 or > 100 || generation is < 1 or > 100)
                throw new InvalidDataException($"Mod row {row}: domain {domain} or generation type {generation} is out of range.");
            foreach (var (column, _) in _columns)
            {
                if (mods.ForeignRow(row, column) is not int stat)
                    continue;
                if (stat >= statIds.Length)
                    throw new InvalidDataException($"Mod row {row}: invalid stat {stat} at column {column}.");
                if (Game == PoeGame.PoE1 && domain == ItemDomain)
                    itemStats.Add(statIds[stat]);
            }
            if (HasSpawnWeights)
            {
                mods.Array(row, SpawnWeightValues, 4, out var values);
                mods.Array(row, SpawnWeightTags, 16, out var tags);
                if (values != tags)
                    throw new InvalidDataException($"Mod row {row}: spawn weight tags and values differ in length.");
            }

            if (domain == AreaDomain && generation is 1 or 2)
            {
                if (mods.String(row, Id).StartsWith("Map", StringComparison.Ordinal))
                    areaAffixes++;
                if (!HasSpawnWeights || mods.HasPositiveInt32(row, SpawnWeightValues))
                    affixes.Add(row);
            }
            else if (domain == AreaDomain && generation == 3 && mods.String(row, Id).StartsWith("MapSupporter", StringComparison.Ordinal))
                supporters.Add(row);
            else if (Game == PoeGame.PoE1 && domain == Poe1AltarDomain &&
                Regex.IsMatch(mods.String(row, Id), "^(HardMode)?(Cleansing|Tangle|Tangled)Altar(Upside|Downside)"))
                altars.Add(row);
        }
        if (areaAffixes < 50)
            throw new InvalidDataException($"Only {areaAffixes} map affixes in domain {AreaDomain}. Check the Mods layout.");
        if (Game == PoeGame.PoE1 && altars.Count < 100)
            throw new InvalidDataException($"Only {altars.Count} Eldritch altar mods. Check the Mods layout.");
        return (affixes, supporters, altars, itemStats);
    }
}

file sealed class Line(StatDescription description, string category)
{
    private readonly Dictionary<string, int> _values = new(StringComparer.Ordinal);

    public string Key => description.Key;
    public string Category => category;
    /// <summary>The English variant a map shows for the values mods roll, with # for every number.</summary>
    public string Text
    {
        get
        {
            var text = Plain(Variant()?.Text ?? Key);
            for (var i = 0; i < description.Stats.Count; i++)
                text = text.Replace("{" + i + "}", "#").Replace("{" + i + ":+d}", "+#").Replace("{" + i + ":d}", "#");
            return text;
        }
    }

    private List<int?> Values() => description.Stats.Select(s => _values.TryGetValue(s, out var v) ? v : (int?)null).ToList();

    private StatText? Variant()
    {
        var values = Values();
        return description.English.FirstOrDefault(e => Matches(e, values)) ?? description.English.FirstOrDefault();
    }

    /// <summary>
    /// Keeps the value furthest from zero that a mod can roll for <paramref name="stat"/>; it picks the variant
    /// of <see cref="Text"/>, such as "#% less" over "#% more".
    /// </summary>
    public void Observe(string stat, int min, int max)
    {
        var value = Math.Abs(max) >= Math.Abs(min) ? max : min;
        if (!_values.TryGetValue(stat, out var current) || Math.Abs(value) > Math.Abs(current))
            _values[stat] = value;
    }

    private static bool Matches(StatText text, List<int?> values)
    {
        for (var i = 0; i < Math.Min(text.Ranges.Count, values.Count); i++)
        {
            if (values[i] is not { } v)
                continue;
            var parts = text.Ranges[i].Split('|');
            if (parts.Length == 1 && parts[0] != "#" && int.TryParse(parts[0], out var exact) && exact != v)
                return false;
            if (parts.Length == 2)
            {
                if (parts[0] != "#" && int.TryParse(parts[0], out var lo) && v < lo)
                    return false;
                if (parts[1] != "#" && int.TryParse(parts[1], out var hi) && v > hi)
                    return false;
            }
        }
        return true;
    }

    /// <summary>
    /// [Keyword|Shown text] becomes Shown text, [Keyword] becomes Keyword, &lt;style&gt;{{Text}} and &lt;rgb(r,g,b)&gt;{{Text}} become Text,
    /// \n becomes a space, and each unnumbered {} or {:+d} gets the number of the stat it stands for.
    /// </summary>
    public static string Plain(string text)
    {
        // <rgb(r,g,b)>{{Text}} is what Color Mods writes, so a patched game reads like an unpatched one.
        text = Regex.Replace(text, @"<rgb\([0-9, ]*\)>\{\{((?:[^{}]|\{[^{}]*\})*)\}\}", m => m.Groups[1].Value);
        text = Regex.Replace(text, @"<[a-z_]+>\{\{?([^{}]+)\}\}?", m => m.Groups[1].Value);
        var next = 0;
        text = Regex.Replace(text, @"\{(:[^{}]*)?\}", m => "{" + next++ + m.Groups[1].Value + "}");
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '[' && text.IndexOf(']', i) is var close and > 0)
            {
                var inner = text[(i + 1)..close];
                var bar = inner.IndexOf('|');
                sb.Append(bar >= 0 ? inner[(bar + 1)..] : inner);
                i = close;
            }
            else
            {
                sb.Append(text[i]);
            }
        }
        return Regex.Replace(sb.ToString().Replace("\\n", " "), " {2,}", " ");
    }
}
