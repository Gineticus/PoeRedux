using System.Text;
using System.Text.RegularExpressions;
using LibBundledGGPK3;
using PoeRedux.Data;
using PoeRedux.Models;
using PoeRedux.Patches.ModColors;

// Writes the list of mod lines that Color Mods offers for one game, read from that game's own files:
// every description line that a map (PoE 1) or waystone (PoE 2) prefix or suffix, a MapSupporter mod (Maven invitations
// and the like) or an Eldritch altar shows, plus the lines ModColorDefaults names for strongboxes and expeditions. The game file is opened read-only.
//
//   dotnet run --project PoeRedux.Tools/ModCatalogGen -- <Content.ggpk or _.index.bin> <poe1|poe2> <output .cs>
if (args.Length != 3 || args[1] is not ("poe1" or "poe2"))
{
    Console.Error.WriteLine("usage: ModCatalogGen <Content.ggpk or _.index.bin> <poe1|poe2> <output .cs>");
    return 2;
}

var game = args[1] == "poe2" ? PoeGame.PoE2 : PoeGame.PoE1;
var layout = ModsLayout.For(game);

using var source = GameIndex.OpenReadOnly(args[0]);
var index = source.Index;
Console.WriteLine($"paths that failed to parse: {index.ParsePaths()}");

byte[] Read(string path) => index.TryGetFile(path, out var file)
    ? file.Read().ToArray()
    : throw new FileNotFoundException("Not in the game index: " + path);

var mods = new Dat64(Read(layout.TablePath("mods")));
var stats = new Dat64(Read(layout.TablePath("stats")));
var tags = new Dat64(Read(layout.TablePath("tags")));
var statIds = Enumerable.Range(0, stats.RowCount).Select(i => stats.String(i, 0)).ToArray();
var tagIds = Enumerable.Range(0, tags.RowCount).Select(i => tags.String(i, 0)).ToArray();
layout.Validate(mods, stats.RowCount);

// Stat description files, by lowercase path.
var csd = index.Files.Values
    .Where(f => f.Path is { } p && p.StartsWith(layout.StatDescriptionDir, StringComparison.Ordinal) && p.EndsWith(".csd", StringComparison.Ordinal))
    .ToDictionary(f => f.Path, f => StatDescriptionFile.Parse(Encoding.Unicode.GetString(f.Read().Span).TrimStart('﻿')), StringComparer.Ordinal);
Console.WriteLine($"{csd.Count} stat description files");

// A description file and the files it includes, in the order the game resolves them.
List<StatDescriptionFile> Chain(string name)
{
    var files = new List<StatDescriptionFile>();
    void Follow(string path)
    {
        path = path.ToLowerInvariant();
        if (!csd.TryGetValue(path, out var file) || files.Contains(file))
            return;
        files.Add(file);
        foreach (var include in file.Includes)
            Follow(include);
    }
    Follow(layout.StatDescriptionDir + name);
    return files;
}
var chain = Chain("map_stat_descriptions.csd");

StatDescription? Describe(string stat, IEnumerable<StatDescriptionFile> files)
{
    foreach (var file in files)
    {
        if (file.Descriptions.FirstOrDefault(d => d.Stats.Contains(stat)) is { } d)
            return d;
        if (file.Hidden.Contains(stat))
            return null;
    }
    return null;
}

// Map or waystone affixes: the area domain, prefix or suffix. PoE 1 keeps spawn weights in the table, and a mod
// with no positive weight never rolls. PoE 2 stores the tags but no weights, so every affix is taken.
var lines = new Dictionary<string, Line>(StringComparer.Ordinal);
var affixes = 0;
for (var row = 0; row < mods.RowCount; row++)
{
    if (mods.Int32(row, ModsLayout.Domain) != layout.AreaDomain || mods.Int32(row, ModsLayout.GenerationType) is not (1 or 2))
        continue;
    var weights = mods.Int32Array(row, ModsLayout.SpawnWeightValues);
    if (layout.HasSpawnWeights && !weights.Any(w => w > 0))
        continue;
    affixes++;

    foreach (var (stat, min, max) in layout.Stats(mods, row))
    {
        var description = Describe(statIds[stat], chain);
        if (description is null)
            continue;
        var line = lines.TryGetValue(description.Key, out var existing) ? existing : lines[description.Key] = new Line(description, Category(description));
        line.Mods.Add(mods.String(row, 0));
        line.Observe(statIds[stat], min, max);
    }
}
Console.WriteLine($"{affixes} affixes, {lines.Count} description lines");

// MapSupporter mods (PoE 1 only): area domain, generation type 3, no spawn weights. Maven invitations are among
// them, but the game files do not say which item rolls each one, so their lines are sorted like map affix lines.
var invitations = 0;
var supporterOnly = new HashSet<Line>();
for (var row = 0; row < mods.RowCount; row++)
{
    if (mods.Int32(row, ModsLayout.Domain) != layout.AreaDomain || mods.Int32(row, ModsLayout.GenerationType) != 3
        || !mods.String(row, ModsLayout.Id).StartsWith("MapSupporter", StringComparison.Ordinal))
        continue;
    invitations++;

    foreach (var (stat, min, max) in layout.Stats(mods, row))
    {
        var description = Describe(statIds[stat], chain);
        if (description is null)
            continue;
        if (!lines.TryGetValue(description.Key, out var line))
        {
            line = lines[description.Key] = new Line(description, Category(description));
            supporterOnly.Add(line);
        }
        line.Mods.Add(mods.String(row, 0));
        // These mods roll far larger values; a line maps share keeps the variant a map shows.
        if (supporterOnly.Contains(line))
            line.Observe(statIds[stat], min, max);
    }
}
Console.WriteLine($"{invitations} MapSupporter mods, {supporterOnly.Count} lines only they have");

// Eldritch altars (PoE 1 only): the Searing Exarch's are CleansingAltar mods, the Eater of Worlds' are Tangle or
// TangledAltar mods, HardMode ones included. Lines that maps also show keep their category; the rest go to Altar.
// Color Mods recolors a block in every description file, so a line whose stats item mods also roll (resistances,
// attack speed and the like) is left out: its color would show on gear too.
var altarMods = 0;
var altarOnly = new HashSet<Line>();
var onGear = new HashSet<string>(StringComparer.Ordinal);
var altarId = new Regex("^(HardMode)?(Cleansing|Tangle|Tangled)Altar(Upside|Downside)");
var altarChain = Chain("primordial_altar_stat_descriptions.csd");
if (game == PoeGame.PoE1 && altarChain.Count == 0)
    throw new InvalidDataException("No primordial_altar_stat_descriptions.csd; the altar description file has moved.");
var itemStats = new HashSet<string>(StringComparer.Ordinal);
for (var row = 0; row < mods.RowCount; row++)
    if (mods.Int32(row, ModsLayout.Domain) == ModsLayout.ItemDomain)
        foreach (var (stat, _, _) in layout.Stats(mods, row))
            itemStats.Add(statIds[stat]);
var defaultKeys = ModColorDefaults.For(game).Select(d => d.Key).ToHashSet(StringComparer.Ordinal);
for (var row = 0; row < mods.RowCount && game == PoeGame.PoE1; row++)
{
    if (mods.Int32(row, ModsLayout.Domain) != ModsLayout.Poe1AltarDomain || !altarId.IsMatch(mods.String(row, ModsLayout.Id)))
        continue;
    altarMods++;

    foreach (var (stat, min, max) in layout.Stats(mods, row))
    {
        var description = Describe(statIds[stat], altarChain);
        if (description is null)
            continue;
        if (!lines.TryGetValue(description.Key, out var line))
        {
            // The defaults pass adds a line ModColorDefaults names even when gear shares it.
            if (description.Stats.Any(itemStats.Contains) && !defaultKeys.Contains(description.Key))
            {
                onGear.Add(description.Key);
                continue;
            }
            line = lines[description.Key] = new Line(description, "Altar");
            altarOnly.Add(line);
        }
        line.Mods.Add(mods.String(row, 0));
        if (altarOnly.Contains(line))
            line.Observe(statIds[stat], min, max);
    }
}
if (game == PoeGame.PoE1 && altarMods < 100)
    throw new InvalidDataException($"Only {altarMods} Eldritch altar mods in domain {ModsLayout.Poe1AltarDomain}; the domain number has probably changed.");
Console.WriteLine($"{altarMods} Eldritch altar mods, {altarOnly.Count} lines only they have, {onGear.Count} left out as gear lines");

// The map files first, then a block in any file that starts with the stat.
StatDescription? DescribeAnywhere(string stat) => Describe(stat, chain)
    ?? csd.Values.Select(f => f.Descriptions.FirstOrDefault(d => d.Key == stat)).FirstOrDefault(d => d is not null);

// Lines the defaults name that are not on map affixes: look them up in every file.
foreach (var entry in ModColorDefaults.For(game).Where(d => !lines.ContainsKey(d.Key)))
{
    var description = DescribeAnywhere(entry.Key);
    if (description is null)
        throw new InvalidDataException($"ModColorDefaults names {entry.Key}, which no description block in the game starts with.");
    var line = new Line(description, entry.Category ?? Category(description));
    lines[description.Key] = line;
    for (var row = 0; row < mods.RowCount; row++)
        foreach (var (stat, min, max) in layout.Stats(mods, row))
            if (statIds[stat] == entry.Key)
                line.Observe(entry.Key, min, max);
}

var missing = ModColorDefaults.For(game).Select(d => d.Key).Where(k => !lines.ContainsKey(k)).ToList();
if (missing.Count > 0)
    throw new InvalidDataException("Defaults without a line: " + string.Join(", ", missing));

WriteCatalog(args[2], game, lines.Values.OrderBy(l => CategoryOrder(l.Category)).ThenBy(l => l.Text, StringComparer.Ordinal).ToList());
Console.WriteLine($"wrote {args[2]}");
return 0;

static string Category(StatDescription d)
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

static int CategoryOrder(string category) => category switch
{
    "Monsters" => 0, "Players" => 1, "Area" => 2, "Rewards" => 3,
    "Strongbox" => 4, "Expedition" => 5, "Altar" => 6, _ => 7,
};

static void WriteCatalog(string path, PoeGame game, List<Line> lines)
{
    var name = game == PoeGame.PoE2 ? "Poe2" : "Poe1";
    var sb = new StringBuilder();
    sb.AppendLine("// <auto-generated>");
    sb.AppendLine($"// Written by PoeRedux.Tools/ModCatalogGen from the {(game == PoeGame.PoE2 ? "PoE 2" : "PoE 1")} game files on {DateTime.Now:yyyy-MM-dd}.");
    sb.AppendLine("// Run it again after a game update instead of editing this file.");
    sb.AppendLine("// </auto-generated>");
    sb.AppendLine();
    sb.AppendLine("namespace PoeRedux.Patches.ModColors;");
    sb.AppendLine();
    sb.AppendLine("public static partial class ModLineCatalog");
    sb.AppendLine("{");
    sb.AppendLine($"    public static IReadOnlyList<ModLine> {name} {{ get; }} =");
    sb.AppendLine("    [");
    foreach (var line in lines)
        sb.AppendLine($"        new({Quote(line.Key)}, {Quote(line.Text)}, {Quote(line.Category)}),");
    sb.AppendLine("    ];");
    sb.AppendLine("}");
    File.WriteAllText(path, sb.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
}

static string Quote(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

/// <summary>Column offsets of Mods.datc64 that this tool reads, checked against the table before use.</summary>
internal sealed record ModsLayout(PoeGame Game, string TableDir, string StatDescriptionDir, int AreaDomain, bool HasSpawnWeights,
    int StatsKey5, int Stat5Min, int StatsKey6, int Stat6Min)
{
    public const int Id = 0;
    public const int Domain = 94;
    public const int GenerationType = 106;
    public const int SpawnWeightTags = 158;
    public const int SpawnWeightValues = 174;
    public const int ItemDomain = 1;
    public const int Poe1AltarDomain = 29;
    private static readonly int[] StatsKeys = [30, 46, 62, 78];
    private const int Stat1Min = 126;

    public static ModsLayout For(PoeGame game) => game == PoeGame.PoE2
        ? new(game, "data/balance/", "data/statdescriptions/", 6, false, 302, 294, 406, 398)
        : new(game, "data/", "metadata/statdescriptions/", 5, true, 286, 278, 391, 383);

    public string TablePath(string table) => TableDir + table + ".datc64";

    public IEnumerable<(int Stat, int Min, int Max)> Stats(Dat64 mods, int row)
    {
        for (var i = 0; i < 4; i++)
            if (mods.ForeignRow(row, StatsKeys[i]) is { } stat)
                yield return (stat, mods.Int32(row, Stat1Min + i * 8), mods.Int32(row, Stat1Min + i * 8 + 4));
        if (mods.ForeignRow(row, StatsKey5) is { } s5)
            yield return (s5, mods.Int32(row, Stat5Min), mods.Int32(row, Stat5Min + 4));
        if (mods.ForeignRow(row, StatsKey6) is { } s6)
            yield return (s6, mods.Int32(row, Stat6Min), mods.Int32(row, Stat6Min + 4));
    }

    /// <summary>Stops before any output when the columns do not hold what this tool expects.</summary>
    public void Validate(Dat64 mods, int statRows)
    {
        if (mods.RowWidth < 420)
            throw new InvalidDataException($"Mods rows are {mods.RowWidth} bytes; the layout needs at least 420.");
        var areaAffixes = 0;
        for (var row = 0; row < mods.RowCount; row++)
        {
            var id = mods.String(row, Id);
            foreach (var column in StatsKeys.Append(StatsKey5).Append(StatsKey6))
                if (mods.ForeignRow(row, column) is { } stat && stat >= statRows)
                    throw new InvalidDataException($"{id}: stat key {stat} at column {column} is past the {statRows} stats.");
            var domain = mods.Int32(row, Domain);
            var generation = mods.Int32(row, GenerationType);
            if (domain is < 1 or > 100 || generation is < 1 or > 100)
                throw new InvalidDataException($"{id}: domain {domain} or generation type {generation} is out of range.");
            if (mods.Int32Array(row, SpawnWeightValues).Count is var values && HasSpawnWeights
                && values != mods.ForeignRowArray(row, SpawnWeightTags).Count)
                throw new InvalidDataException($"{id}: spawn weight tags and values differ in length.");
            if (domain == AreaDomain && generation is 1 or 2 && id.StartsWith("Map", StringComparison.Ordinal))
                areaAffixes++;
        }
        if (areaAffixes < 50)
            throw new InvalidDataException($"Only {areaAffixes} map affixes in domain {AreaDomain}; the domain number has probably changed.");
    }
}

internal sealed class Line(StatDescription description, string category)
{
    private readonly Dictionary<string, int> _values = new(StringComparer.Ordinal);

    public string Key => description.Key;
    public string Category => category;
    public List<string> Mods { get; } = [];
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

/// <summary>A game index opened for reading only, shared with anything else that has the file open.</summary>
internal sealed class GameIndex : IDisposable
{
    private readonly IDisposable _owner;

    private GameIndex(LibBundle3.Index index, IDisposable owner)
    {
        Index = index;
        _owner = owner;
    }

    public LibBundle3.Index Index { get; }

    public static GameIndex OpenReadOnly(string path)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (path.EndsWith(".ggpk", StringComparison.OrdinalIgnoreCase))
        {
            var ggpk = new BundledGGPK(stream, false, false);
            return new GameIndex(ggpk.Index, ggpk);
        }
        // _.index.bin finds its bundles in its own folder.
        var bundles = new SharedBundleFactory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var index = new LibBundle3.Index(stream, false, false, bundles);
        return new GameIndex(index, index);
    }

    public void Dispose() => _owner.Dispose();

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
