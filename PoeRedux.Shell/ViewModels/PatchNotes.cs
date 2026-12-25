namespace PoeRedux.ViewModels;

/// <summary>
/// What each patch changes in the game files, shown above its settings. Every file and value named here was
/// checked in both games on 18 Nov 2026, the Monster Icons ones on 4 Dec 2026.
/// </summary>
public static class PatchNotes
{
    public static string For(string patchId) => patchId switch
    {
        "color-mods" => "Recolors chosen map and waystone mod lines in the game's stat descriptions.",
        "monster-hp" => "Gives every monster 1 base life and energy shield in monster.ot, so a life bar shows over each.",
        "camera" => "Sets the starting zoom in character.ot and removes the game's own camera moves.",
        "minimap" => "Edits the two minimap shaders so the whole map shows from the start.",
        "unique-items" => "Adds minimap icons and names to selected unique drops.",
        "monster-icons" => "Adds minimap icons to bosses, monsters by rarity and chosen objects.",
        "atlas-fog" => "Adjust the fog over unexplored Atlas regions. Lower values reveal more terrain while keeping the original shape of the fog.",
        "environment" => "Switches off weather layers in every area's .env file.",
        "light" => "Switches off light layers in every area's .env file.",
        "shadow" => "Sets shadows_enabled to false in every area's .env file.",
        "post-process" => "Switches off filters in the screen shader postprocessuber.hlsl.",
        "particles" => "Removes particles and trails (.pet, .trl). Shop effects are kept by default.",
        "effects" => "Removes skill, buff and monster visuals (.epk, .ao). Their sounds stay on.",
        "mtx" => "Empties shop effects under metadata/effects/microtransactions except the kept folders.",
        "corpse" => "Stops drawing a monster a second after it dies; a revived monster shows again.",
        "delirium" => "Replaces the Delirium fog and ash with empty objects.",
        "loading-screen" => "Hides every element of the loading screen layouts.",
        "black-screen" => "Strips effects, materials and shaders across the game files, for tests only.",
        _ => "",
    };
}
