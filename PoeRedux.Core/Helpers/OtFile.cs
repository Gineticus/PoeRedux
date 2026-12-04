using System.Text.RegularExpressions;

namespace PoeRedux.Helpers;

/// <summary>
/// Object type files (.ot): their top-level blocks, extends lines and the order in which the client builds an
/// object's components from them.
/// </summary>
/// <remarks>
/// The client creates Positioned first, then loads the extends parents (recursively, parents first, in file order)
/// and appends each file's top-level blocks in file order; a name already in the list keeps its first place.
/// client { } and server { } blocks are left out, and GEAL blocks are scripts. The client reads exactly these
/// components, in this order, from the data the server sends when it creates the object, and the server writes that
/// data from its own unchanged files. A client-side edit that adds or moves a top-level component therefore breaks
/// every object of the type. Components inside client { } come after them and are never read from the network.
/// These are the rules LocalExile found in the PoE 1 client and checked live (scripts/re/ot_components.py).
/// </remarks>
internal static partial class OtFile
{
    /// <param name="Start">Index of the first character of the block's name.</param>
    /// <param name="Open">Index of the block's '{'.</param>
    /// <param name="Close">Index of the block's matching '}'.</param>
    public readonly record struct Block(string Name, int Start, int Open, int Close);

    /// <param name="Parents">Paths of the extends lines, lower case and without ".ot"; "nothing" is left out.</param>
    /// <param name="Sections">Names of the top-level blocks that are components, in file order.</param>
    /// <param name="IsAbstract">The file says "abstract": the game never creates an object of this type.</param>
    public sealed record TypeInfo(IReadOnlyList<string> Parents, IReadOnlyList<string> Sections, bool IsAbstract);

    /// <summary>
    /// The top-level blocks of <paramref name="text"/> in file order, client and server blocks included.
    /// Strings in double or single quotes and comments are skipped. An unbalanced file yields the blocks before the fault.
    /// </summary>
    public static List<Block> TopLevelBlocks(string text)
    {
        var blocks = new List<Block>();
        int depth = 0, open = -1, start = -1;
        var name = "";
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '"' or '\'')
            {
                var end = text.IndexOf(c, i + 1);
                if (end < 0)
                    break;
                i = end;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                var end = text.IndexOf('\n', i + 2);
                if (end < 0)
                    break;
                i = end;
            }
            else if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                var end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0)
                    break;
                i = end + 1;
            }
            else if (c == '{')
            {
                if (depth == 0)
                {
                    open = i;
                    (name, start) = IdentifierBefore(text, i);
                }
                depth++;
            }
            else if (c == '}' && depth > 0)
            {
                depth--;
                if (depth == 0)
                    blocks.Add(new Block(name, start, open, i));
            }
        }
        return blocks;
    }

    private static (string Name, int Start) IdentifierBefore(string text, int brace)
    {
        var end = brace;
        while (end > 0 && char.IsWhiteSpace(text[end - 1]))
            end--;
        var start = end;
        while (start > 0 && (char.IsLetterOrDigit(text[start - 1]) || text[start - 1] == '_'))
            start--;
        return (text[start..end], start);
    }

    /// <summary>
    /// Adds <paramref name="lines"/> (each ending with a line break) at the end of the first top-level block named
    /// <paramref name="blockName"/>, or returns <see langword="null"/> when the file has no such block.
    /// </summary>
    public static string? AddToBlock(string text, string blockName, string lines)
    {
        var found = TopLevelBlocks(text).FirstOrDefault(b => b.Name == blockName);
        if (found.Name != blockName)
            return null;

        // Put the lines before the indentation of the closing brace, on a line of their own.
        var at = found.Close;
        while (at > found.Open + 1 && text[at - 1] is ' ' or '\t')
            at--;
        return text[at - 1] == '\n'
            ? text.Insert(at, lines)
            : text.Insert(found.Close, "\r\n" + lines);
    }

    public static TypeInfo Parse(string text)
    {
        var parents = ExtendsLine().Matches(text)
            .Select(m => m.Groups[1].Value.ToLowerInvariant())
            .Where(p => p != "nothing")
            .ToList();
        var sections = TopLevelBlocks(text)
            .Select(b => b.Name)
            .Where(n => n is not ("client" or "server" or "GEAL") && n.Length > 0)
            .ToList();
        return new TypeInfo(parents, sections, AbstractLine().IsMatch(text));
    }

    /// <summary>"metadata/monsters/Monster.ot" and "Metadata/Monsters/Monster" both become "metadata/monsters/monster".</summary>
    public static string Key(string path)
    {
        var key = path.ToLowerInvariant();
        return key.EndsWith(".ot", StringComparison.Ordinal) ? key[..^3] : key;
    }

    /// <summary>
    /// The components the client reads from the network for <paramref name="type"/>, in order, with the blocks of
    /// <paramref name="added"/> appended to the top-level blocks of the files they are keyed by. Null when a file of
    /// the extends chain is not in <paramref name="types"/>.
    /// </summary>
    public static List<string>? ComponentOrder(
        string type, IReadOnlyDictionary<string, TypeInfo> types, IReadOnlyDictionary<string, string[]>? added = null)
    {
        var order = new List<string> { "Positioned" };
        var loading = new HashSet<string>(StringComparer.Ordinal);
        var complete = true;

        void Load(string key)
        {
            if (!types.TryGetValue(key, out var info))
            {
                complete = false;
                return;
            }
            if (!loading.Add(key))
                return;
            foreach (var parent in info.Parents)
                Load(parent);
            loading.Remove(key);

            IEnumerable<string> sections = info.Sections;
            if (added is not null && added.TryGetValue(key, out var more))
                sections = sections.Concat(more);
            foreach (var section in sections)
            {
                if (!order.Contains(section))
                    order.Add(section);
            }
        }

        Load(type);
        return complete ? order : null;
    }

    public static bool Inherits(string type, string ancestor, IReadOnlyDictionary<string, TypeInfo> types)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>([type]);
        while (stack.Count > 0)
        {
            if (!types.TryGetValue(stack.Pop(), out var info))
                continue;
            foreach (var parent in info.Parents)
            {
                if (parent == ancestor)
                    return true;
                if (seen.Add(parent))
                    stack.Push(parent);
            }
        }
        return false;
    }

    /// <summary>
    /// True when a top-level block <paramref name="section"/> appended to the file <paramref name="fileKey"/> leaves
    /// the component order of every type that inherits it unchanged. Abstract types are skipped, as the game never
    /// creates them. A type whose extends chain leads to a file missing from <paramref name="types"/> counts as changed.
    /// </summary>
    public static bool AddedSectionKeepsOrder(IReadOnlyDictionary<string, TypeInfo> types, string fileKey, string section)
    {
        if (!types.ContainsKey(fileKey))
            return false;
        var added = new Dictionary<string, string[]>(StringComparer.Ordinal) { [fileKey] = [section] };
        foreach (var (key, info) in types)
        {
            if (info.IsAbstract || !Inherits(key, fileKey, types))
                continue;
            var before = ComponentOrder(key, types);
            var after = ComponentOrder(key, types, added);
            if (before is null || after is null || !before.SequenceEqual(after, StringComparer.Ordinal))
                return false;
        }
        return true;
    }

    [GeneratedRegex(@"^[ \t]*extends[ \t]+""([^""]+)""", RegexOptions.Multiline)]
    private static partial Regex ExtendsLine();

    [GeneratedRegex(@"^[ \t]*abstract[ \t]*\r?$", RegexOptions.Multiline)]
    private static partial Regex AbstractLine();
}
