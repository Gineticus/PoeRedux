namespace PoeRedux.Patches;

// PoE 2 keeps the emitters and the objects that trigger them in the same folder for most encounters.
internal static class Poe2Effects
{
    internal static readonly string[] Shared =
    [
        // Interactions, markers and monster modifiers
        "metadata/effects/environment/wells",
        "metadata/effects/environment/endgame/rituals",
        "metadata/effects/environment/endgame/shrines",
        "metadata/effects/environment/endgame/strongboxes",
        "metadata/effects/environment/league_expedition_new/volatileverisium",
        "metadata/effects/spells/target_ground",
        "metadata/effects/spells/unblockable_marker",
        "metadata/effects/spells/monsters_effects/archnemesis_four",
        "metadata/effects/spells/monsters_effects/monster_mods",
        "metadata/effects/spells/monsters_effects/league_affliction/affliction_mods",
        // Endgame, Abyss and Breach
        "metadata/effects/spells/monsters_effects/endgame_four",
        "metadata/effects/spells/monsters_effects/league_abyss/explodingrunes",
        "metadata/effects/spells/monsters_effects/league_abyss/kulemak",
        "metadata/effects/spells/monsters_effects/league_abyss/doomboss",
        "metadata/effects/spells/monsters_effects/league_abyss/consumeboss",
        "metadata/effects/spells/monsters_effects/breach/breachoverseerboss",
        "metadata/effects/spells/monsters_effects/breach/mainhive_breach_portal",
        "metadata/effects/spells/monsters_effects/breach/stabilised_breach_portal",
        // Delirium, Incursion, Ritual and the Trial of Chaos
        "metadata/effects/spells/monsters_effects/league_delirium/deliriumobject",
        "metadata/effects/spells/monsters_effects/league_delirium/kosis",
        "metadata/effects/spells/monsters_effects/league_delirium/tangmazu",
        "metadata/effects/spells/monsters_effects/league_incursion/warden_boss",
        "metadata/effects/spells/monsters_effects/league_ritual/lightning_ritual",
        "metadata/effects/spells/monsters_effects/league_ritual/chaos_ritual",
        "metadata/effects/spells/monsters_effects/league_ritual/fire_ritual",
        "metadata/effects/spells/monsters_effects/league_ritual/ritual_rune",
        "metadata/effects/spells/monsters_effects/league_ultimatum/mechanics",
        "metadata/effects/spells/monsters_effects/league_ultimatum/trialmaster_boss",
    ];

    internal static readonly string[] Particles =
    [
        "metadata/particles/monster_effects/rare_explode",
        "metadata/particles/monster_effects/strongbox_explode",
        "metadata/particles/monster_effects/monster_mods",
        "metadata/particles/monster_effects/nemesis_mods",
        "metadata/particles/monster_effects/league_affliction/affliction_mods",
    ];

    internal static readonly string[] Objects =
    [
        "metadata/effects/spells/player_portal",
        "metadata/effects/spells/monsters_effects/rare_explode",
        "metadata/effects/spells/monsters_effects/strongbox_explode",
        "metadata/monsters/deliriumtangmazu",
        "metadata/monsters/marakethsanctumtrial",
        "metadata/monsters/trialmaster",
        "metadata/monsters/leagueultimatum",
        "metadata/monsters/leagueritual",
        "metadata/monsters/atlasbosses",
    ];
}
