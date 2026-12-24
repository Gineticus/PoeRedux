using LibBundle3.Nodes;
using PoeRedux.Helpers;

namespace PoeRedux.Patches;

public class Corpse : IPatch
{
    public string Id => "corpse";
    public string Name => "Corpses";
    public string Description => "Bodies vanish a second after death";

    public void Collect(DirectoryNode root, PatchPlan plan) =>
        HideCorpses(root, plan, immediate: false);

    private const string Marker = "// PoE Redux: corpses";
    private const string Timer = "poeredux_hide_corpse";

    internal static void HideCorpses(DirectoryNode root, PatchPlan plan, bool immediate)
    {
        var monster = GameTree.FindFile(root, "metadata/monsters/monster.ot");
        if (monster is null)
            return;
        plan.Add(monster, Utf16.Edit(data => Edit(data, immediate)));
    }

    internal static string? Edit(string data, bool immediate)
    {
        // Keep the original Life and Actor components in place. Black Screen can target the same file.
        var blocks = OtFile.TopLevelBlocks(data);
        var life = blocks.FirstOrDefault(b => b.Name == "Life");
        if (life.Name is null || !data.AsSpan(life.Open + 1, life.Close - life.Open - 1).IsWhiteSpace()
            || !blocks.Any(b => b.Name == "Actor") || data.Contains(Marker, StringComparison.Ordinal))
            return null;

        // A fast revive must cancel the pending hide. Kulemak returns with Emerge2/Emerge3
        // instead of the Revive action, so the Life event has to handle that path too.
        var cancel = immediate ? "" : $"CancelStateTimer( {Timer} ); ";
        var hide = immediate ? "DisableRendering();" : $"{cancel}StartStateTimer( {Timer}, 1.0 );";
        var show = cancel + "EnableRendering();";
        var script = $$"""
                {{Marker}}
                Life
                {
                    on_spawned_dead = { RemoveEffects(); DisableRendering(); }
                    on_death = { {{hide}} }
                    on_revive = { {{show}} }
                }
                Actor
                {
                    on_start_Revive = { RemoveEffects(); {{show}} }
                }

            """;
        if (!immediate)
            script += $$"""
                    StateMachine
                    {
                        on_timer_{{Timer}} = { DisableRendering(); }
                    }

                """;
        return OtFile.AddToBlock(data, "client", script.ReplaceLineEndings("\r\n"));
    }
}
