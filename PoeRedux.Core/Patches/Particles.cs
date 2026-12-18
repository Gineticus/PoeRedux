using LibBundle3.Nodes;
using PoeRedux.Helpers;
using PoeRedux.Models;

namespace PoeRedux.Patches;

/// <summary>Empties the particle emitters (.pet) and trails (.trl) of the whole game, shop effects aside.</summary>
public class Particles(PoeGame game = PoeGame.PoE1) : FolderSweepPatch
{
    // What the game's own empty particle files hold.
    internal static readonly FileTransform Blank = _ => Utf16.WithBom("0");

    public override string Id => "particles";
    public override string Name => "Particles";
    public override string Description => "No particle effects";
    public override string Root => "metadata";
    public override IReadOnlyList<string> Extensions { get; } = [".pet", ".trl"];
    public override IReadOnlyList<string> Excluded { get; } = [Mtx.Folder];

    private static readonly string[] Poe2Kept =
    [
        "metadata/particles/monster_effects/rare_explode",
        "metadata/particles/monster_effects/strongbox_explode",
        "metadata/particles/monster_effects/monster_mods",
        "metadata/particles/monster_effects/nemesis_mods",
        "metadata/particles/monster_effects/league_affliction/affliction_mods",
    ];

    // League mechanics, bosses and what the player clicks on: the particles show what to do or what to avoid.
    public override IReadOnlyList<string> DefaultKept { get; } =
    [
        .. game == PoeGame.PoE2 ? Effects.SharedPoe2Kept : [],
        .. game == PoeGame.PoE2 ? Poe2Kept : [],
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
