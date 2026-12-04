using LibBundle3.Nodes;
using PoeRedux.Helpers;

namespace PoeRedux.Patches;

public class MonsterHP : IPatch
{
    public string Id => "monster-hp";
    public string Name => "Monster Life Bars";
    public string Description => "A life bar over every monster";
    public PatchGroup Group => PatchGroup.Readability;

    public void Collect(DirectoryNode root, PatchPlan plan)
    {
        var monster = GameTree.FindFile(root, "metadata/monsters/monster.ot");
        if (monster is not null)
            plan.Add(monster, Utf16.Edit(PatchMonsterFile));
    }

    // Two stats after item_drop_slots = 1 in the Stats block give every monster a life bar.
    private static string? PatchMonsterFile(string data)
    {
        if (data.Contains("base_maximum_energy_shield = 1") || data.Contains("base_maximum_life = 1"))
            return null;
        var lines = data.Split("\r\n").ToList();
        var index = lines.FindIndex(x => x.Contains("item_drop_slots = 1"));
        if (index == -1)
            return null;
        lines.Insert(index + 1, "\tbase_maximum_life = 1");
        lines.Insert(index + 1, "\tbase_maximum_energy_shield = 1");
        return string.Join("\r\n", lines);
    }
}
