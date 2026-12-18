using LibBundle3.Nodes;
using PoeRedux.Helpers;

namespace PoeRedux.Patches;

public class Delirium : IPatch
{
    public string Id => "delirium";
    public string Name => "Delirium";
    public string Description => "No Delirium fog or ash";

    private const string Environment = "metadata/effects/environment/league_affliction/";
    private const string Weather = "metadata/effects/weather_attachments/league_delirium/";
    private const string Spells = "metadata/effects/spells/monsters_effects/league_delirium/";

    private static readonly HashSet<string> Fog = ["AnimatedRender", "FixedMesh", "Lights", "SoundEvents"];
    private static readonly HashSet<string> Ash = ["ParticleEffects", "WindEvents", "Lights", "SoundEvents"];
    private static readonly HashSet<string> Emitter = ["ParticleEffects"];

    public void Collect(DirectoryNode root, PatchPlan plan)
    {
        void Add(string path, FileTransform transform)
        {
            if (GameTree.FindFile(root, path) is { } file)
                plan.Add(file, transform);
        }

        var fog = Utf16.Edit(Edit);
        Add(Environment + "fogattachment.ao", fog);
        Add(Environment + "fogattachment_debug.ao", fog);
        Add(Environment + "ashes.ao", Utf16.Edit(text => AoFile.EmptyClientBlocks(text, Ash)));

        // Keep the wind_stream_01 attachment that draws the directional ribbons.
        Add(Weather + "guidingfog.ao", Utf16.Edit(text => AoFile.EmptyClientBlocks(text, Fog)));
        Add(Spells + "fog_origin.ao", Utf16.Edit(text => AoFile.EmptyClientBlocks(text, Emitter)));
        Add(Spells + "fog_origin/fx/fog_start_01/line.pet", Particles.Blank);
    }

    internal static string? Edit(string data)
    {
        // The regular fog spawns ashes outside the client block.
        var detached = AoFile.EmptyTopLevelBlock(data, "AttachedAnimatedObject");
        var result = AoFile.EmptyClientBlocks(detached, Fog);
        return result == data ? null : result;
    }
}
