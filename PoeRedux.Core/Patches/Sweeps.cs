using LibBundle3.Nodes;
using PoeRedux.Helpers;

namespace PoeRedux.Patches;

// The three effect patches work as PoeSmoother's zero particles, zero effects and Performance do: particle files and
// effect packs are replaced by empty ones, objects (.ao) lose the blocks that draw effects, and the kept folders are
// PoeSmoother's. Its lists were read from the PoE 1 files it wrote on 4 Dec 2026, compared with the original game
// files, leaving out folders whose files the game already ships empty. Shop effects live in their own patch, so the
// other two leave metadata/effects/microtransactions alone.

/// <summary>Empties the particle emitters (.pet) and trails (.trl) of the whole game, shop effects aside.</summary>
public class Particles : FolderSweepPatch
{
    // What the game's own empty particle files hold, and what PoeSmoother writes.
    internal static readonly FileTransform Blank = _ => Utf16.WithBom("0");

    public override string Id => "particles";
    public override string Name => "Particles";
    public override string Description => "No particle effects";
    public override PatchGroup Group => PatchGroup.VisualNoise;
    public override string Root => "metadata";
    public override IReadOnlyList<string> Extensions { get; } = [".pet", ".trl"];
    public override IReadOnlyList<string> Excluded { get; } = [Mtx.Folder];

    // League mechanics, bosses and what the player clicks on: the particles show what to do or what to avoid.
    public override IReadOnlyList<string> DefaultKept { get; } =
    [
        // Items, map devices, NPCs, portals and waypoints
        "metadata/items",
        "metadata/mapdevices",
        "metadata/npc",
        "metadata/effects/spells/portal",
        "metadata/effects/environment/hideout/waypoint",
        "metadata/effects/environment/hideout/waypoint_hidewarprune",
        "metadata/effects/environment/league_deepwater/waypoint",
        "metadata/particles/enviro_effects/waypoint",
        "metadata/particles/enviro_effects/league_delve/waypoint",
        "metadata/particles/enviro_effects/league_delve/waypoint_02",
        "metadata/effects/environment/shrine",
        "metadata/particles/enviro_effects/dark_shrines",
        "metadata/effects/misc/upgraded_side_area",
        "metadata/effects/environment/hideout/delirium",
        // Labyrinth traps, curse orbs and ground to avoid
        "metadata/particles/enviro_effects/labyrinth",
        "metadata/particles/curses_02/orbs",
        "metadata/particles/ground_effects_v2/ice_mercury",
        "metadata/particles/monster_effects/league_3_9_0/skills/volatile",
        "metadata/particles/monster_effects/act4/revenant",
        // Atlas bosses: the Maven, the Chimera, Sirus, Drox
        "metadata/effects/spells/monsters_effects/atlasofworldsbosses",
        "metadata/particles/monster_effects/atlasofworldsbosses/chimera",
        "metadata/particles/enviro_effects/act3/blood_temple",
        "metadata/particles/ground_effects_v2/smoke_blind_chimera",
        "metadata/effects/spells/monsters_effects/atlasexiles/orion",
        "metadata/particles/monster_effects/atlasexiles/orion",
        "metadata/particles/monster_effects/atlasexiles/adjudicator",
        "metadata/particles/monster_effects/atlasexiles/adjudicatormonsters",
        // Monster auras and Archnemesis
        "metadata/effects/spells/monsters_effects/aura",
        "metadata/effects/spells/monsters_effects/league_archnemesis",
        "metadata/particles/monster_effects/league_bestiary/mods_skills/auras/bestiary_emblem.pet",
        // Abyss
        "metadata/effects/environment/abyss_chasm",
        "metadata/effects/environment/league_abysstwo",
        "metadata/particles/enviro_effects/abyss_chasm",
        // Affliction
        "metadata/particles/monster_effects/league_affliction/affliction_boss_final",
        "metadata/particles/monster_effects/league_affliction/affliction_phys_boss",
        "metadata/particles/monster_effects/league_affliction/encounter_object",
        // Azmeri
        "metadata/effects/spells/monsters_effects/league_azmeri/clickable_object",
        "metadata/effects/spells/monsters_effects/league_azmeri/guiding_light",
        "metadata/effects/spells/monsters_effects/league_azmeri/resources/guiding_light",
        "metadata/effects/spells/monsters_effects/league_azmeri/resources/wisp_doodads",
        // Blight
        "metadata/particles/enviro_effects/chests/league_blight",
        "metadata/particles/monster_effects/league_blight/blight_portal_type",
        // Breach
        "metadata/effects/environment/breach",
        "metadata/effects/spells/monsters_effects/breach/boss_hand_fx",
        "metadata/effects/spells/monsters_effects/breach/tulandashboss",
        "metadata/effects/spells/monsters_effects/breach/wildbreachboss",
        // Deepwater
        "metadata/effects/environment/league_deepwater/batysphere",
        "metadata/effects/environment/league_deepwater/craftingapparatus",
        "metadata/effects/environment/league_deepwater/extractiondevice",
        "metadata/effects/environment/league_deepwater/fairgravesbarrier",
        "metadata/effects/environment/league_deepwater/filming",
        "metadata/effects/environment/league_deepwater/ghostflamelanterns",
        "metadata/effects/environment/league_deepwater/indicater",
        "metadata/effects/environment/league_deepwater/shiptank",
        "metadata/effects/environment/league_deepwater/stonecircles",
        "metadata/effects/environment/league_deepwater/water",
        "metadata/effects/spells/monsters_effects/league_deepwater/crabminiboss",
        "metadata/effects/spells/monsters_effects/league_deepwater/deepwaterboss",
        "metadata/effects/spells/monsters_effects/league_deepwater/general_effects",
        "metadata/effects/spells/monsters_effects/league_deepwater/graftsystem",
        "metadata/effects/spells/monsters_effects/league_deepwater/mechanics",
        "metadata/effects/spells/monsters_effects/league_deepwater/notables",
        // Delve and Incursion
        "metadata/particles/monster_effects/league_delve/general",
        "metadata/particles/enviro_effects/league_incursion",
        // Expedition
        "metadata/effects/spells/monsters_effects/league_expedition",
        "metadata/effects/spells/monsters_effects/league_expedition_new",
        // Faridun
        "metadata/effects/environment/league_faridun",
        "metadata/effects/spells/monsters_effects/league_faridun/goldenvolatile",
        "metadata/effects/spells/monsters_effects/league_faridun/varashta",
        // Kalguur and Settlers
        "metadata/effects/environment/league_kalguuransettlers",
        "metadata/effects/spells/monsters_effects/leaguekalguur",
        "metadata/terrain/doodads/leagues/settlers",
        // Legion
        "metadata/effects/spells/monsters_effects/league_legion/monolith",
        "metadata/particles/monster_effects/league_legion/endgame",
        "metadata/particles/monster_effects/league_legion/eternalempire",
        "metadata/particles/monster_effects/league_legion/karui",
        "metadata/particles/monster_effects/league_legion/maraketh",
        "metadata/particles/monster_effects/league_legion/rewardsystem",
        "metadata/particles/monster_effects/league_legion/templar",
        "metadata/particles/monster_effects/league_legion/vaal",
        // Necropolis, Ritual, Sanctum and Ultimatum
        "metadata/effects/spells/monsters_effects/league_necropolis/lyciaboss",
        "metadata/effects/spells/monsters_effects/league_ritual/cold_ritual",
        "metadata/effects/environment/league_sanctum",
        "metadata/effects/spells/monsters_effects/league_sanctum",
        "metadata/effects/spells/monsters_effects/league_hellscape/mechanics",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/fx/arena_limit.pet",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/fx/poison_cloud.pet",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/fx/poison_cloud_loop.pet",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/fx/poison_cloud_loop_cyl.pet",
        "metadata/effects/spells/monsters_effects/league_ultimatum/general_combat/fx/vaal_ape/blood_impact.pet",
    ];

    protected override FileTransform TransformFor(FileNode file) => Blank;
}

/// <summary>
/// Empties the effect packs (.epk) of the whole game, shop effects aside: the glows, overlays and particles that
/// scripts put on a model with AddEffectPack, such as buffs, auras, ailments and monster mods. In objects (.ao) it
/// empties the blocks that draw effects (see <see cref="EffectBlocks"/>).
/// </summary>
public class Effects : FolderSweepPatch
{
    // An effect pack with nothing in it, as PoeSmoother writes.
    internal static readonly FileTransform Blank = _ => Utf16.WithBom("");

    // The parts of an object (.ao) that draw effects, emptied as PoeSmoother's Performance does: particles, trails,
    // render settings, effect meshes, ground decals, wind, lights and attached effect packs; screen shake too, which
    // Performance keeps. Animation, skeleton, character meshes and sounds stay (Performance empties SoundEvents too;
    // here sounds are kept on purpose).
    internal static readonly HashSet<string> EffectBlocks =
    [
        "ParticleEffects", "TrailsEffects", "AnimatedRender", "FixedMesh", "DecalEvents", "WindEvents", "Lights", "EffectPack",
        "ScreenShake",
    ];

    internal static readonly FileTransform CleanObject = Utf16.Edit(text =>
        AoFile.EmptyClientBlocks(text, EffectBlocks) is var cleaned && cleaned != text ? cleaned : null);

    public override string Id => "effects";
    public override string Name => "Effects";
    public override string Description => "No skill, buff and monster effects";
    public override PatchGroup Group => PatchGroup.VisualNoise;
    public override string Root => "metadata";
    public override IReadOnlyList<string> Extensions { get; } = [".epk", ".ao"];
    public override IReadOnlyList<string> Excluded { get; } = [Mtx.Folder];

    // League mechanics, bosses and what the player clicks on: the effect is the warning or the way.
    public override IReadOnlyList<string> DefaultKept { get; } =
    [
        // Items, map devices, NPCs, the terrain and quest objects
        "metadata/effects/quest",
        "metadata/items",
        "metadata/mapdevices",
        "metadata/npc",
        "metadata/questobjects/act5",
        "metadata/questobjects/act8",
        "metadata/terrain",
        // Portals, waypoints, shrines, clickable things and league scenery
        "metadata/effects/environment/act5/entrance_portal",
        "metadata/effects/environment/act8",
        "metadata/effects/environment/aow/elder/elder_portal",
        "metadata/effects/environment/artifacts",
        "metadata/effects/environment/clickable_objects",
        "metadata/effects/environment/eclipse_league",
        "metadata/effects/environment/hideout/delirium",
        "metadata/effects/environment/hideout/waypoint",
        "metadata/effects/environment/hideout/waypoint_hidewarprune",
        "metadata/effects/environment/lab_portals",
        "metadata/effects/environment/league_incursion/alva_cazar_altar",
        "metadata/effects/environment/maps",
        "metadata/effects/environment/redportal",
        "metadata/effects/environment/shrine",
        "metadata/effects/environment/tempest_league",
        "metadata/effects/environment/waypoint",
        "metadata/effects/misc/synthesis_zana_portal",
        "metadata/effects/misc/upgraded_side_area",
        "metadata/effects/spells/monsters_effects/league_azmeri/clickable_object",
        "metadata/effects/spells/monsters_effects/league_blight/blight_portal_type",
        "metadata/effects/spells/portal",
        "metadata/effects/weather_attachments/act4",
        // Labyrinth traps and ground to avoid
        "metadata/effects/environment/labyrinth/traps",
        "metadata/effects/spells/ground_effects/caustic",
        "metadata/effects/spells/ground_effects/chimera_smoke",
        "metadata/effects/spells/ground_effects/evil",
        "metadata/effects/spells/ground_effects/evil_red",
        "metadata/effects/spells/ground_effects_v2/caustic_arrow_ground",
        "metadata/effects/spells/ground_effects_v2/desecrated",
        "metadata/effects/spells/ground_effects_v2/desecrated_maligaro",
        "metadata/effects/spells/ground_effects_v2/desecrated_red",
        "metadata/effects/spells/ground_effects_v2/smoke_blind_chimera",
        "metadata/effects/spells/ground_effects_v3/caustic",
        // Atlas bosses and influences: the Maven, Sirus, Drox, the Conquerors
        "metadata/effects/environment/atlasexiles",
        "metadata/effects/spells/monsters_effects/atlasexiles/adjudicator",
        "metadata/effects/spells/monsters_effects/atlasexiles/adjudicatormonsters",
        "metadata/effects/spells/monsters_effects/atlasexiles/orion",
        "metadata/effects/spells/monsters_effects/atlasofworldsbosses",
        "metadata/monsters/atlasexiles/adjudicatorinfluencemonsters",
        "metadata/monsters/atlasexiles/arenamechanics",
        "metadata/monsters/atlasexiles/basiliskinfluencemonsters",
        "metadata/monsters/atlasexiles/crusaderinfluencemonsters",
        "metadata/monsters/atlasexiles/eyrieinfluencemonsters",
        "metadata/monsters/atlasexiles/orionarenaobjects",
        // Monster auras and Archnemesis
        "metadata/effects/spells/monsters_effects/aura",
        "metadata/effects/spells/monsters_effects/aura_2013",
        "metadata/effects/spells/monsters_effects/league_archnemesis",
        // Abyss
        "metadata/effects/environment/abyss_chasm",
        "metadata/effects/environment/league_abysstwo",
        "metadata/effects/spells/monsters_effects/league_abyss/abyss_lich",
        "metadata/effects/spells/monsters_effects/league_abyss/abyss_lich_2",
        "metadata/effects/spells/monsters_effects/league_abyss/abyss_lich_3",
        "metadata/effects/spells/monsters_effects/league_abyss/farudincorpsestrider",
        "metadata/effects/spells/monsters_effects/league_abyss/soulslash/wave",
        // Affliction
        "metadata/effects/spells/monsters_effects/league_affliction/affliction_boss_final",
        "metadata/effects/spells/monsters_effects/league_affliction/affliction_phys_boss",
        "metadata/effects/spells/monsters_effects/league_affliction/encounter_object",
        "metadata/effects/spells/monsters_effects/league_affliction/endgame",
        "metadata/monsters/leagueaffliction/demons/finalbossdeathzones",
        // Azmeri
        "metadata/effects/spells/monsters_effects/league_azmeri/resources/guiding_light",
        "metadata/effects/spells/monsters_effects/league_azmeri/resources/wisp_doodads",
        "metadata/monsters/leagueazmeri/bansheeremake",
        "metadata/monsters/leagueazmeri/fallengods",
        "metadata/monsters/leagueazmeri/giantuglytoadcritter",
        "metadata/monsters/leagueazmeri/guidinglight",
        "metadata/monsters/leagueazmeri/specialcorpses/demonboss",
        "metadata/monsters/leagueazmeri/voodookingboss",
        // Blight
        "metadata/chests/blightchests",
        "metadata/effects/spells/monsters_effects/league_blight/blight_paths",
        "metadata/effects/spells/monsters_effects/league_blight/fungal_core",
        "metadata/effects/spells/monsters_effects/league_blight/npc",
        "metadata/effects/spells/monsters_effects/league_blight/pump",
        "metadata/effects/spells/monsters_effects/league_blight/rewardsystem",
        // Breach
        "metadata/effects/environment/breach",
        "metadata/effects/spells/monsters_effects/breach/boss_death",
        "metadata/effects/spells/monsters_effects/breach/boss_escape",
        "metadata/effects/spells/monsters_effects/breach/boss_hand_fx",
        "metadata/effects/spells/monsters_effects/breach/commander_spawn",
        "metadata/effects/spells/monsters_effects/breach/tulandashboss",
        "metadata/effects/spells/monsters_effects/breach/wildbreachboss",
        // Deepwater
        "metadata/effects/environment/league_deepwater",
        "metadata/effects/spells/monsters_effects/league_deepwater/crabminiboss",
        "metadata/effects/spells/monsters_effects/league_deepwater/deepwaterboss",
        "metadata/effects/spells/monsters_effects/league_deepwater/general_effects",
        "metadata/effects/spells/monsters_effects/league_deepwater/graftsystem",
        "metadata/effects/spells/monsters_effects/league_deepwater/mechanics",
        "metadata/effects/spells/monsters_effects/league_deepwater/notables",
        "metadata/monsters/leaguedeepwater/crabminiboss",
        "metadata/monsters/leaguedeepwater/deepwaterboss",
        // Expedition
        "metadata/effects/spells/monsters_effects/league_expedition",
        "metadata/effects/spells/monsters_effects/league_expedition_new",
        "metadata/miscellaneousobjects/expedition",
        "metadata/monsters/leagueexpedition/apparitionboss",
        "metadata/monsters/leagueexpedition/npc",
        "metadata/monsters/leagueexpedition/olroth",
        "metadata/monsters/leagueexpedition/reaperboss",
        "metadata/monsters/leagueexpedition/urchin",
        // Faridun
        "metadata/effects/environment/league_faridun",
        "metadata/effects/spells/monsters_effects/league_faridun/goldenvolatile",
        "metadata/effects/spells/monsters_effects/league_faridun/varashta",
        "metadata/miscellaneousobjects/faridun",
        // Harvest
        "metadata/effects/spells/monsters_effects/leagueharvest/monster_plants/bulb/boss",
        "metadata/effects/spells/monsters_effects/leagueharvest/monster_plants/bulb/tier_03",
        "metadata/effects/spells/monsters_effects/leagueharvest/monster_plants/scale/boss",
        "metadata/effects/spells/monsters_effects/leagueharvest/monster_plants/scale/tier_03",
        "metadata/effects/spells/monsters_effects/leagueharvest/monster_plants/thorn/boss",
        "metadata/effects/spells/monsters_effects/leagueharvest/monster_plants/thorn/tier_03",
        "metadata/miscellaneousobjects/harvest",
        // Heist
        "metadata/effects/spells/monsters_effects/league_heist/bosses",
        "metadata/effects/spells/monsters_effects/league_heist/robot",
        // Kalguur and Settlers
        "metadata/effects/environment/league_kalguuransettlers",
        "metadata/effects/spells/monsters_effects/leaguekalguur",
        // Legion
        "metadata/effects/spells/monsters_effects/league_legion/endgame",
        "metadata/effects/spells/monsters_effects/league_legion/monolith",
        "metadata/effects/spells/monsters_effects/league_legion/rewardsystem",
        // Necropolis
        "metadata/effects/spells/monsters_effects/league_necropolis/lyciaboss",
        // Prophecy
        "metadata/effects/spells/monsters_effects/prophecy_league",
        // Ritual
        "metadata/effects/spells/monsters_effects/league_ritual/cold_ritual",
        // Sanctum
        "metadata/effects/environment/league_sanctum",
        "metadata/effects/spells/monsters_effects/league_hellscape/mechanics",
        "metadata/effects/spells/monsters_effects/league_sanctum",
        // Ultimatum
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/arena_limit.ao",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/poison_cloud.ao",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics/poison_cloud_large.ao",
        // Voodoo King
        "metadata/monsters/voodookingboss",
    ];

    protected override FileTransform TransformFor(FileNode file) =>
        file.Name.EndsWith(".ao", StringComparison.OrdinalIgnoreCase) ? CleanObject : Blank;
}

/// <summary>
/// Empties shop effects: particles, trails, effect packs and the effect parts of objects, for auras, armour, weapons,
/// pets, wings and on-kill effects.
/// Skill effects, portals and map devices stay, so that what you cast and click on stays visible.
/// </summary>
public class Mtx : FolderSweepPatch
{
    internal const string Folder = "metadata/effects/microtransactions";

    public override string Id => "mtx";
    public override string Name => "Microtransactions";
    public override string Description => "No shop cosmetic effects";
    public override PatchGroup Group => PatchGroup.VisualNoise;
    public override string Root => Folder;
    public override IReadOnlyList<string> Extensions { get; } = [".pet", ".trl", ".epk", ".ao"];

    public override IReadOnlyList<string> DefaultKept { get; } =
    [
        "metadata/effects/microtransactions/misc/mapdevice",
        "metadata/effects/microtransactions/spells",
        "metadata/effects/microtransactions/town_portals",
    ];

    protected override FileTransform TransformFor(FileNode file) => Path.GetExtension(file.Name).ToLowerInvariant() switch
    {
        ".epk" => Effects.Blank,
        ".ao" => Effects.CleanObject,
        _ => Particles.Blank,
    };
}
