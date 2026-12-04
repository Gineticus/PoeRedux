using LibBundle3.Nodes;
using PoeRedux.Helpers;

namespace PoeRedux.Patches;

public class Corpse : IPatch
{
    public string Id => "corpse";
    public string Name => "Corpses";
    public string Description => "Bodies vanish a second after death";
    public PatchGroup Group => PatchGroup.VisualNoise;

    public void Collect(DirectoryNode root, PatchPlan plan) =>
        HideCorpses(root, plan, onDeath: "{Delay( 1.0, { DisableRendering(); } );}");

    private const string EmptyLife = "Life\r\n{\r\n}";
    private const string IdleLine = "slow_animations_go_to_idle = true\r\n}";

    /// <summary>
    /// Edits metadata/monsters/monster.ot: monsters that spawn dead are not rendered, <paramref name="onDeath"/>
    /// runs when a monster dies, and a revived monster is rendered again. The file is changed only when both places
    /// are there: hiding corpses without rendering revived monsters again would make them invisible.
    /// </summary>
    internal static void HideCorpses(DirectoryNode root, PatchPlan plan, string onDeath)
    {
        var monster = GameTree.FindFile(root, "metadata/monsters/monster.ot");
        if (monster is null)
            return;
        plan.Add(monster, Utf16.Edit(data =>
        {
            if (!data.Contains(EmptyLife, StringComparison.Ordinal) || !data.Contains(IdleLine, StringComparison.Ordinal))
                return null;
            return data
                .Replace(EmptyLife, "Life\r\n{\r\n\ton_spawned_dead = {RemoveEffects(); DisableRendering();}\r\n\ton_death = " + onDeath + "\r\n}", StringComparison.Ordinal)
                .Replace(IdleLine, "slow_animations_go_to_idle = true\r\n\ton_start_Revive = {RemoveEffects(); EnableRendering();}\r\n}", StringComparison.Ordinal);
        }));
    }
}
