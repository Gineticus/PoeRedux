# PoeRedux

![Window](Images/window.png)

PoeRedux edits the files of Path of Exile and Path of Exile 2 to change what the game shows: map mod colors, camera zoom, the minimap and minimap icons, and weather, light, effects and other visual noise. It keeps the original of every file it changes, and **Restore original** puts them back.

## Patches

Click a patch to see its settings in the panel on the right; the switch turns it on or off.

| Patch | What it does |
|---|---|
| Camera | Sets the starting zoom, from 1.2 to 10, and removes the game's own camera moves. Presets from 1.2 to 2.4 are one click away. |
| Minimap | Shows the whole minimap from the start. The exploration boundary and the faint tint of unexplored areas share color and opacity settings. Floor and edges have separate controls. |
| Color Mods | Gives chosen map and waystone mod lines a group color: Dangerous, Annoying, Good, Great or Neutral. Group colors can be changed, and each line can move to another group or stay uncolored. The list is read from the game's own mod data, so it holds every line a map or waystone can roll, plus strongbox, Expedition and altar lines in PoE 1. |
| Monster Icons | Adds minimap icons to monsters by rarity, to bosses and to chosen objects: Breach chests, and in PoE 1 also Delve chests, Azmeri wisps and Bestiary beasts. Each switch can use any icon from the game's own icon sheet. |
| Unique Items | Shows the name and a configurable minimap icon for each selected unique drop until pickup. Search by name or filter by selection. Only identifiable variants are listed. |
| Atlas Fog | Adjusts fog over unexplored Atlas regions in PoE 2. Use 0% for clear terrain, 50% for partial shading (default), or 100% for the original fog. |
| Monster Life Bars | Shows a life bar over every monster. |
| Environment | Turns off fog, screen fog, rain, clouds and other weather layers, each with its own switch. |
| Light | Turns off sun and moon light, the light around your character, reflections and bounced light. |
| Shadows | Turns off shadows. |
| Screen Filters | Turns off dark screen edges, background blur and gray-out. |
| Delirium | Removes the fog and ash, including the second fog layer in PoE 2. |
| Corpses | Makes bodies vanish a second after monsters die. |
| Particles, Effects, Microtransactions | Remove particle, skill, buff and shop effects. Each patch has its own list of folders to keep, including exceptions for boss mechanics, dangerous ground, portals, map devices and waypoints. |
| Loading Screen | Hides the loading screen picture, tip and area name. |
| Black Screen | Makes the game screen black. Experimental. |

## Installation

1. Go to the [Releases page](https://github.com/Gineticus/PoeRedux/releases).
2. Download the latest `PoeRedux-vX.Y.Z-win-x64.exe`.
3. Run it. It needs no installation and no separate .NET runtime.

## Using it

1. Choose **PoE 1** or **PoE 2** at the top, then the game file with **Browse**: `Content.ggpk` in the standalone client's folder, or `Bundles2\_.index.bin` in a Steam or Epic install.
2. Turn on the patches you want. **All on** above a column turns on, or off, the whole column.
3. Close the game and click **Apply**.

Apply always starts from the original files: a patch you turn off gets its files back on the next Apply, and changing a setting does not stack on the earlier result. A game update replaces patched files, so apply again after each update.

The status bar at the bottom shows the progress of an Apply or Restore, then its result; otherwise it shows how many game files are patched. Its dot is green after a success, yellow after a warning and red after an error.

Settings are saved in `%LOCALAPPDATA%\PoeRedux\settings.json`. Every Apply and Restore writes a log to `%LOCALAPPDATA%\PoeRedux\Logs`; attach it to a bug report.

## Backups

Before a patch changes a game file for the first time, PoeRedux copies the original into a backup:

```
%LOCALAPPDATA%\PoeRedux\Backups\
    poe1.zip, poe1.2.zip, ...    originals (Path of Exile 1)
    poe1.backup.json             which files PoeRedux changed and what it wrote
    poe2.zip, poe2.2.zip, ...    originals (Path of Exile 2)
    poe2.backup.json
```

**Restore original** writes the originals back and deletes the backup. If a game update replaced a file after PoeRedux changed it, that file is left as the update made it: its stored original belongs to the old game version.

The trash button next to Restore original deletes the backup after asking. Do not delete it while patches are applied: without it, Restore original cannot undo them. On Steam, *Properties > Installed Files > Verify integrity of game files* replaces changed files with Steam's copies. In the standalone client, `PackCheck.exe` does the same.

## System requirements

- Windows 10 version 2004 or later, or Windows 11.

## Support

For bugs and suggestions, open an issue in the [GitHub repository](https://github.com/Gineticus/PoeRedux/issues).
