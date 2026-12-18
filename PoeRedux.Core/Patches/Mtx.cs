using LibBundle3.Nodes;

namespace PoeRedux.Patches;

/// <summary>
/// Empties shop effects: particles, trails, effect packs and the effect parts of objects, for auras, armour, weapons,
/// pets, wings, on-kill and skill effects.
/// Portals, waypoints and map devices stay: some map device effects show the state of the device, such as how many
/// portals are open.
/// </summary>
public class Mtx : FolderSweepPatch
{
    internal const string Folder = "metadata/effects/microtransactions";

    public override string Id => "mtx";
    public override string Name => "Microtransactions";
    public override string Description => "No shop cosmetic effects";
    public override string Root => Folder;
    public override IReadOnlyList<string> Extensions { get; } = [".pet", ".trl", ".epk", ".ao"];

    public override IReadOnlyList<string> DefaultKept { get; } =
    [
        "metadata/effects/microtransactions/hideout/mapdevice",
        "metadata/effects/microtransactions/misc/mapdevice",
        "metadata/effects/microtransactions/town_portals",
        "metadata/effects/microtransactions/waypoint",
    ];

    protected override FileTransform TransformFor(FileNode file) => Path.GetExtension(file.Name).ToLowerInvariant() switch
    {
        ".epk" => Effects.Blank,
        ".ao" => Effects.CleanObject,
        _ => Particles.Blank,
    };
}
