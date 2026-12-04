namespace PoeRedux.ViewModels;

/// <summary>
/// What each patch changes in the game files, shown above its settings. Every file and value named here was
/// checked in both games on 18 Nov 2026, the Monster Icons ones on 4 Dec 2026.
/// </summary>
public static class PatchNotes
{
    public static string For(string patchId, Models.PoeGame game) => patchId switch
    {
        "color-mods" => "Recolors chosen lines in the game's stat description files. The list holds every line that map and waystone prefixes and suffixes can show, read from the game's own mod data, plus strongbox, Expedition and altar lines.",
        "monster-hp" => "Gives every monster 1 base life and 1 base energy shield in metadata/monsters/monster.ot.",
        "camera" => "Sets the starting zoom in metadata/characters/character.ot.",
        "minimap" => "Edits the two minimap shaders, minimap_visibility_pixel.hlsl and minimap_blending_pixel.hlsl.",
        "monster-icons" => game == Models.PoeGame.PoE1
            ? "For bosses it adds monster_minimap_icon, the stat the game uses for its own monster icons, to standalonemapboss.ot, bossbase.ot and bosslifebar.ot. The rarity switches add client scripts to monster.ot, character.ot and TargetMarker1-4.ot: your character makes trackers that find monsters by rarity with the game's EnemiesNearbyTracker, and each such monster gets an icon that moves with it and goes away when it dies. Monsters whose type gives them a game icon (red beasts, monsters with an icon stat) get none. With distant icons on, every monster gets one icon as soon as the client knows it, and the tracker swaps it for the rarity icon up close. Each object has a switch of its own: the 20 Bestiary beasts, Breach and Delve chests and the Azmeri objects get a marker in a client block of their own."
            : "For bosses it adds monster_minimap_icon, the stat the game uses for its own monster icons, to bossbase.ot and bossbasestandalone.ot. The rarity switches add client scripts to monster.ot, character.ot and TargetMarker1-4.ot: your character makes trackers that find monsters by rarity with the game's EnemiesNearbyTracker, and each such monster gets an icon that moves with it and goes away when it dies. Monsters whose type gives them a game icon (red beasts, monsters with an icon stat) get none. With distant icons on, every monster gets one icon as soon as the client knows it, and the tracker swaps it for the rarity icon up close. Each object has a switch of its own: Breach chests get a marker in a client block of their own.",
        "atlas-fog" => "Empties the Atlas fog of war shader graph, worldmap_fogofwar.fxgraph.",
        "environment" => "Switches off layers in every area's .env file.",
        "light" => "Switches off light layers in every area's .env file.",
        "shadow" => "Sets shadows_enabled to false in every area's .env file.",
        "post-process" => "Switches off filters in the screen shader postprocessuber.hlsl.",
        "particles" => "Empties every particle file (.pet, .trl) of the game, as PoeSmoother's zero particles does, except shop effects and the folders kept below.",
        "effects" => "Empties every effect pack (.epk) of the game, as PoeSmoother's zero effects does: the glows, overlays and particles that buffs, auras, ailments and monster mods put on models. In objects (.ao) it empties the blocks that draw effects (particles, trails, render settings, effect meshes, decals, wind, lights, effect packs) as PoeSmoother's Performance does, and screen shake too, but keeps the sounds. Shop effects and the folders kept below stay.",
        "mtx" => "Empties the particles, trails and effect packs (.pet, .trl, .epk) under metadata/effects/microtransactions and the effect blocks of its objects (.ao), except in the folders kept below.",
        "corpse" => "Adds two events to metadata/monsters/monster.ot: a monster that appears already dead is not drawn, and a monster that dies stops being drawn a second later. A revived monster is drawn again.",
        "delirium" => "Replaces the Delirium fog and ash objects in metadata/effects/environment/league_affliction with empty ones.",
        "loading-screen" => "Adds visible = false to every element of the loading screen layouts in metadata/ui/loadingstate.",
        "black-screen" => "Strips effects, materials, shaders and area settings across the game files. Many visuals go missing; use it to test, not to play.",
        _ => "",
    };
}
