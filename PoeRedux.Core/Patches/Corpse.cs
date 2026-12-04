using LibBundle3.Nodes;
using PoeRedux.Helpers;
using System.Text.RegularExpressions;

namespace PoeRedux.Patches;

public class Corpse : IPatch
{
    public string Id => "corpse";
    public string Name => "Corpses";
    public string Description => "Bodies vanish a second after death";
    public PatchGroup Group => PatchGroup.VisualNoise;

    public void Collect(DirectoryNode root, PatchPlan plan) =>
        HideCorpses(root, plan, onDeath: "{Delay( 1.0, { DisableRendering(); } );}");

    // The empty top-level Life block: over three lines in PoE 1, "Life {}" in PoE 2. Life inside client { } is
    // indented, so it never matches.
    private static readonly Regex EmptyLife = new(@"^Life(?:\r\n\{\r\n\}| \{\})(?=\r\n|\z)", RegexOptions.Multiline);

    // The top-level Actor block, up to its closing brace: the lines inside are indented.
    private static readonly Regex ActorEnd = new(@"^Actor\r\n\{\r\n.*?\r\n(?=\}(?:\r\n|\z))", RegexOptions.Multiline | RegexOptions.Singleline);

    /// <summary>
    /// Edits metadata/monsters/monster.ot of either game: monsters that spawn dead are not rendered,
    /// <paramref name="onDeath"/> runs when a monster dies, and a revived monster is rendered again. The file is
    /// changed only when both blocks are there: hiding corpses without rendering revived monsters again would make
    /// them invisible.
    /// </summary>
    internal static void HideCorpses(DirectoryNode root, PatchPlan plan, string onDeath)
    {
        var monster = GameTree.FindFile(root, "metadata/monsters/monster.ot");
        if (monster is null)
            return;
        plan.Add(monster, Utf16.Edit(data => Edit(data, onDeath)));
    }

    internal static string? Edit(string data, string onDeath)
    {
        var life = EmptyLife.Match(data);
        var actor = ActorEnd.Match(data);
        if (!life.Success || !actor.Success)
            return null;
        // The later block first, so the earlier one's index still holds.
        var edits = new[]
        {
            (Index: life.Index, Length: life.Length,
                Text: "Life\r\n{\r\n\ton_spawned_dead = {RemoveEffects(); DisableRendering();}\r\n\ton_death = " + onDeath + "\r\n}"),
            (Index: actor.Index + actor.Length, Length: 0,
                Text: "\ton_start_Revive = {RemoveEffects(); EnableRendering();}\r\n"),
        };
        foreach (var (index, length, text) in edits.OrderByDescending(e => e.Index))
            data = data.Remove(index, length).Insert(index, text);
        return data;
    }
}
