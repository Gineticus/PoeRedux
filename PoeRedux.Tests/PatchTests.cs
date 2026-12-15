using PoeRedux.Models;
using PoeRedux.Patches;
using PoeRedux.Patches.ModColors;
using PoeRedux.Services;
using System.Text.Json.Nodes;
using Xunit;

namespace PoeRedux.Tests;

public class PatchTests
{
    // The two statements as PoE 1 ships them (shaders/minimap_blending_pixel.hlsl, 18 Nov 2026).
    private const string Blending =
        "\tfloat4 walkable_color = float4(1.0f, 1.0f, 1.0f, 0.01f);\r\n" +
        "\tfloat4 walkability_map_color = lerp(walkable_color, float4(0.5f, 0.5f, 1.0f, 0.5f), walkable_to_edge_ratio);\r\n";

    private const string Visibility =
        "\tif (visibility_fully_revealed > 0.5f)\r\n" +
        "\t\tres_color = float4(1.0f, 0.0f, 0.0f, 1.0f);\r\n" +
        "\treturn res_color;\r\n";

    [Fact]
    public void Minimap_RecolorsFloorAndEdgesAndKeepsFixedReveal()
    {
        var blending = Minimap.Recolor(Blending, "float4(0.0f, 0.0f, 0.0f, 0.3f)", "float4(12.0f, 12.0f, 12.0f, 0.1f)");
        Assert.Equal(
            "\tfloat4 walkable_color = float4(0.0f, 0.0f, 0.0f, 0.3f);\r\n" +
            "\tfloat4 walkability_map_color = lerp(walkable_color, float4(12.0f, 12.0f, 12.0f, 0.1f), walkable_to_edge_ratio);\r\n",
            blending);

        var visibility = Minimap.RevealFloor(Visibility);
        Assert.Contains("res_color = float4(1.0f, 0.0f, 0.0f, 1.0f);\r\n\tres_color = max(res_color, 0.18f);\r\n", visibility);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Minimap_RewritesItsOwnOutputInsteadOfStacking(string newline)
    {
        var once = Minimap.RevealFloor(Visibility.ReplaceLineEndings(newline))!;
        Assert.Equal(once.ReplaceLineEndings(newline), once);
        var twice = Minimap.RevealFloor(once.Replace("0.18f", "0.5f"))!;
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(twice, "max\\(res_color"));
        Assert.Equal(once, twice);
    }

    [Fact]
    public void Minimap_FindsNothingInAnUnknownShader()
    {
        Assert.Null(Minimap.Recolor("float4 x = 1;", "a", "b"));
        Assert.Null(Minimap.RevealFloor("return 0;"));
    }

    [Fact]
    public void Minimap_SettingsRoundTrip()
    {
        var minimap = new Minimap { BoundaryColor = new Rgb(8, 255, 0), BoundaryOpacity = 0.75, EdgeColor = new Rgb(1, 2, 3) };
        Assert.False(minimap.IsDefault);
        var saved = minimap.SaveSettings()!;
        var loaded = new Minimap();
        loaded.LoadSettings(saved);
        Assert.Equal(minimap.BoundaryColor, loaded.BoundaryColor);
        Assert.Equal(0.75, loaded.BoundaryOpacity);
        Assert.Equal(new Rgb(1, 2, 3), loaded.EdgeColor);
        Assert.Equal(Minimap.DefaultWalkableOpacity, loaded.WalkableOpacity);
        Assert.Null(new Minimap().SaveSettings());
        loaded.LoadSettings(JsonNode.Parse("""{"boundaryOpacity":0.5,"walkableOpacity":0.1}""")!.AsObject());
        Assert.Equal(Minimap.DefaultBoundaryColor, loaded.BoundaryColor);
        Assert.Null(loaded.SaveSettings());
        loaded.BoundaryOpacity = 0;
        loaded.WalkableOpacity = 0.3;
        loaded.ResetSettings();
        Assert.True(loaded.IsDefault);
        Assert.Equal(0.5, loaded.BoundaryOpacity);
        Assert.Equal(0.1, loaded.WalkableOpacity);
        Assert.Equal(0.1, loaded.EdgeOpacity);
        Assert.Null(loaded.SaveSettings());
    }

    [Fact]
    public void Minimap_BoundaryAndFillShareColorWithFixedReveal()
    {
        const string blend = "shaders/minimap_blending_pixel.hlsl";
        const string visibility = "shaders/minimap_visibility_pixel.hlsl";
        const string blue = "float4(0.0f, 0.5f, 1.0f, 0.5f)";
        var shader = Blending + "\twalkability_map_color = lerp(walkability_map_color * float4(1.0f, 1.0f, 1.0f, visibility), " +
            blue + ", pow(saturate(unexplored_edge), 25.0f));";
        var ascii = System.Text.Encoding.ASCII;
        using var game = new SyntheticGame(new Dictionary<string, byte[]>
        {
            [blend] = ascii.GetBytes(shader),
            [visibility] = ascii.GetBytes(Visibility),
        });
        var patch = new Minimap { BoundaryColor = new Rgb(0, 255, 0), BoundaryOpacity = 0.5 };
        PatchResult Apply() => game.Use(index => PatchRunner.Run(index, [patch], PoeGame.PoE2));
        Assert.Equal(2, Apply().FilesWritten);
        var files = game.ReadAll();
        Assert.Contains("max(res_color, 0.18f)", ascii.GetString(files[visibility]));
        var green = ascii.GetString(files[blend]);
        Assert.Contains("visibility), float4(0.0f, 1.0f, 0.0f, 0.5f), pow(saturate(unexplored_edge), 25.0f)", green);
        Assert.DoesNotContain(blue, green);
        Assert.Equal(0, Apply().FilesWritten);
        patch.BoundaryOpacity = 0;
        Assert.Equal(1, Apply().FilesWritten);
        Assert.Contains("float4(0.0f, 1.0f, 0.0f, 0.5f), 0.0f * pow(saturate(unexplored_edge)", ascii.GetString(game.ReadAll()[blend]));
        patch.BoundaryOpacity = 0.25;
        Assert.Equal(1, Apply().FilesWritten);
        Assert.Contains("float4(0.0f, 1.0f, 0.0f, 0.5f), 0.5f * pow(saturate(unexplored_edge)", ascii.GetString(game.ReadAll()[blend]));
        patch.BoundaryOpacity = 1;
        Assert.Equal(1, Apply().FilesWritten);
        Assert.Contains("float4(0.0f, 1.0f, 0.0f, 1.0f), pow(saturate(unexplored_edge)", ascii.GetString(game.ReadAll()[blend]));
        patch.ResetSettings();
        Assert.Equal(1, Apply().FilesWritten);
        var defaults = ascii.GetString(game.ReadAll()[blend]);
        Assert.Contains($"visibility), {blue}, pow(saturate(unexplored_edge)", defaults);
        Assert.Contains("walkable_color = float4(0.0f, 0.0f, 0.0f, 0.1f)", defaults);
    }

    [Fact]
    public void Camera_ClampsAndRoundsZoom()
    {
        Assert.Equal(Camera.MaxZoom, new Camera { ZoomLevel = 15 }.ZoomLevel);
        Assert.Equal(1.6, new Camera { ZoomLevel = 1.63 }.ZoomLevel);
        var camera = new Camera();
        camera.LoadSettings(new JsonObject { ["zoom"] = 1.8 });
        Assert.Equal(1.8, camera.ZoomLevel);
    }

    [Fact]
    public void LoadingScreen_HidesEveryBlockOnce()
    {
        const string ui = "begin Frame\r\n\tid = a;\r\n\tbegin Frame based on b\r\n\t\tid = b;\r\n\tend\r\nend";
        var once = LoadingScreen.Hide(ui)!;
        Assert.Equal(
            "begin Frame\r\n\tvisible = false;\r\n\tmouse_enabled = false;\r\n\tid = a;\r\n" +
            "\tbegin Frame based on b\r\n\t\tvisible = false;\r\n\t\tmouse_enabled = false;\r\n\t\tid = b;\r\n\tend\r\nend",
            once);
        Assert.Null(LoadingScreen.Hide(once));
    }

    [Fact]
    public void SwitchPatch_SavesOnlyTheSwitchesTurnedOff()
    {
        var light = new Light();
        Assert.Null(light.SaveSettings());
        light.Off.Add("player_light");
        var saved = light.SaveSettings()!;

        var loaded = new Light();
        loaded.LoadSettings(saved);
        Assert.Equal(["player_light"], loaded.Off);

        loaded.LoadSettings(new JsonObject { ["off"] = new JsonArray("no_such_switch") });
        Assert.Empty(loaded.Off);
    }

    [Fact]
    public void FolderSweep_SavesChangesFromTheDefaultList()
    {
        var mtx = new Mtx();
        mtx.Kept.Remove("metadata/effects/microtransactions/waypoint");
        mtx.Kept.Add("metadata/effects/microtransactions/pets");
        var saved = mtx.SaveSettings()!;

        var loaded = new Mtx();
        loaded.LoadSettings(saved);
        Assert.Contains("metadata/effects/microtransactions/pets", loaded.Kept);
        Assert.DoesNotContain("metadata/effects/microtransactions/waypoint", loaded.Kept);
        Assert.Contains("metadata/effects/microtransactions/town_portals", loaded.Kept);
    }

    [Fact]
    public void Corpses_FindTheBlocksOfBothGames()
    {
        const string OnDeath = "{ DisableRendering(); }";
        const string Revive = "\ton_start_Revive = {RemoveEffects(); EnableRendering();}\r\n}";
        // As PoE 1 writes them (18 Nov 2026), and as PoE 2 does (4 Dec 2026), with client { } blocks that must stay.
        var poe1 = string.Join("\r\n", "Life", "{", "}", "", "Actor", "{", "\tbasic_action = \"Move\"",
            "\tslow_animations_go_to_idle = true", "}", "", "client", "{", "\tLife", "\t{", "\t}", "}", "");
        var poe2 = string.Join("\r\n", "Buffs {}", "", "Life {}", "", "Animated {}", "", "Actor", "{",
            "\tbasic_action = \"Move\"", "\tslow_animations_go_to_idle = false", "}", "", "Monster {}", "", "client", "{",
            "\tLife {}", "}", "");

        var edited1 = Corpse.Edit(poe1, OnDeath);
        Assert.NotNull(edited1);
        Assert.StartsWith("Life\r\n{\r\n\ton_spawned_dead = {RemoveEffects(); DisableRendering();}\r\n\ton_death = " + OnDeath + "\r\n}\r\n", edited1);
        Assert.Contains("\tslow_animations_go_to_idle = true\r\n" + Revive, edited1);
        Assert.Contains("\tLife\r\n\t{\r\n\t}", edited1); // the client's own block stays empty

        var edited2 = Corpse.Edit(poe2, OnDeath);
        Assert.NotNull(edited2);
        Assert.Contains("\r\nLife\r\n{\r\n\ton_spawned_dead = {RemoveEffects(); DisableRendering();}\r\n", edited2);
        Assert.Contains("\tslow_animations_go_to_idle = false\r\n" + Revive + "\r\n\r\nMonster {}", edited2);
        Assert.Contains("\tLife {}", edited2);

        Assert.Null(Corpse.Edit(edited2!, OnDeath)); // Life is no longer empty
        Assert.Null(Corpse.Edit("Life {}\r\n", OnDeath)); // no Actor block
    }

    [Fact]
    public void MonsterFilePatches_SayWhenTheirTextIsGone()
    {
        const string Path = "metadata/monsters/monster.ot";
        var shipped = string.Join("\r\n", "version 2", "Stats", "{", "\titem_drop_slots = 1", "}", "Life", "{", "}",
            "Actor", "{", "\tslow_animations_go_to_idle = true", "}", "");
        var updated = string.Join("\r\n", "version 2", "Stats", "{", "}", "Animated", "{", "}", "");

        using (var game = new SyntheticGame(new Dictionary<string, byte[]> { [Path] = SyntheticGame.Utf16(shipped) }))
        {
            Corpse corpse = new();
            MonsterHP bars = new();
            var result = game.Use(index => PatchRunner.Run(index, [corpse, bars], PoeGame.PoE1));
            Assert.Empty(result.PatchesThatFoundNothing);
            var text = SyntheticGame.Text(game.ReadAll()[Path]);
            Assert.Contains("\ton_start_Revive = {RemoveEffects(); EnableRendering();}", text);
            Assert.Contains("\tbase_maximum_life = 1", text);
        }

        using (var game = new SyntheticGame(new Dictionary<string, byte[]> { [Path] = SyntheticGame.Utf16(updated) }))
        {
            Corpse corpse = new();
            MonsterHP bars = new();
            var result = game.Use(index => PatchRunner.Run(index, [corpse, bars], PoeGame.PoE1));
            Assert.Equal([corpse, bars], result.PatchesThatFoundNothing); // the file is there, its text is not
            Assert.Equal(0, result.FilesWritten);
        }
    }

    [Fact]
    public void Delirium_WritesGameLineEnds_AndOnlyChangedObjects()
    {
        var fog = string.Join("\r\n", "version 3", "extends \"Metadata/FmtParent\"", "", "client", "{",
            "\tAnimatedRender", "\t{", "\t\tanimation = \"fog\"", "\t}", "}");
        var stripped = Delirium.Edit(fog);
        Assert.NotNull(stripped);
        Assert.DoesNotContain("fog\"", stripped);
        Assert.Contains("\t\tcannot_be_disabled = true", stripped);
        Assert.DoesNotContain("\n", stripped.Replace("\r\n", ""));

        Assert.Null(Delirium.Edit(stripped)); // already stripped
        Assert.Null(Delirium.Edit("version 3\r\nabstract")); // no parent this patch knows
    }

    [Fact]
    public void Delirium_StripsTheSecondScreenFogButLeavesOtherRigsAlone()
    {
        const string dir = "metadata/effects/weather_attachments/league_delirium/";
        const string fog = dir + "guidingfog.ao";
        const string wind = dir + "wind_stream_01.ao";
        const string origin = "metadata/effects/spells/monsters_effects/league_delirium/fog_origin.ao";
        var original = new Dictionary<string, byte[]>
        {
            [fog] = SyntheticGame.Utf16("version 3\r\nextends \"Metadata/FmtParent\"\r\n" +
                "AttachedAnimatedObject { attached_object = \"<root> wind_stream_01.ao\" }\r\n" +
                "client { AnimatedRender { RenderPasses = 'fog' } FixedMesh { fixed_mesh = \"fog.fmt\" } }"),
            [wind] = SyntheticGame.Utf16("version 3\r\nextends \"Metadata/Parent\"\r\nAnimationController {}"),
            [origin] = SyntheticGame.Utf16("version 3\r\nextends \"Metadata/Parent\"\r\nAnimationController {}"),
        };
        using var game = new SyntheticGame(original);
        PatchResult Apply() => game.Use(i => PatchRunner.Run(i, [new Delirium()], PoeGame.PoE2));
        Assert.Equal(1, Apply().FilesWritten);
        var after = game.ReadAll();
        var text = SyntheticGame.Text(after[fog]);
        Assert.Contains("Metadata/FmtParent", text);
        Assert.DoesNotContain("FixedMesh", text);
        Assert.DoesNotContain("RenderPasses", text);
        Assert.DoesNotContain("wind_stream", text);
        Assert.Equal(original[wind], after[wind]);
        Assert.Equal(original[origin], after[origin]);
        Assert.Equal(0, Apply().FilesWritten);
        game.Use(i => PatchRunner.Restore(i, PoeGame.PoE2));
        Assert.Equal(original, game.ReadAll());
    }

    [Fact]
    public void Poe2MarkersAreKeptByDefaultAndEachListCanBeEdited()
    {
        const string marker = "metadata/effects/spells/unblockable_marker";
        const string pulse = marker + "/fx/pulse.pet";
        const string pack = marker + "/epk/unblockable.epk";
        const string fire = "metadata/particles/ground_effects/fire/fire.pet";
        var files = new Dictionary<string, byte[]>
        {
            [pulse] = SyntheticGame.Utf16("pulse"),
            [pack] = SyntheticGame.Utf16("pack"),
            [fire] = SyntheticGame.Utf16("fire"),
            ["data/balance/groundeffects.datc64"] = [0], // Folder exclusions must not read this table.
        };
        using var game = new SyntheticGame(files);
        var patches = PatchCatalog.Create(PoeGame.PoE2).Where(p => p is Particles or Effects).ToArray();
        Assert.Equal(2, patches.Length);
        PatchResult Apply(params IPatch[] selected) => game.Use(i => PatchRunner.Run(i, selected, PoeGame.PoE2));
        Assert.Equal(1, Apply(patches).FilesWritten);
        Assert.Equal("0", SyntheticGame.Text(game.ReadAll()[fire]));
        var particles = patches.OfType<Particles>().Single();
        particles.Kept.Remove(marker);
        var loaded = new Particles(PoeGame.PoE2);
        loaded.LoadSettings(particles.SaveSettings()!);
        Assert.Equal(1, Apply(loaded, new Effects(PoeGame.PoE2)).FilesWritten);
        var after = game.ReadAll();
        Assert.Equal("0", SyntheticGame.Text(after[pulse]));
        Assert.Equal(files[pack], after[pack]);
        Assert.All(PatchCatalog.Create(PoeGame.PoE1).OfType<FolderSweepPatch>(), patch =>
            Assert.DoesNotContain(marker, patch.Kept));
    }

    [Fact]
    public void EffectSweeps_EmptyTheirFiles_AndLeaveShopEffectsToTheirOwnPatch()
    {
        string Ao = string.Join("\r\n", "version 3", "extends \"Metadata/Parent\"", "", "client", "{",
            "\tSkinMesh", "\t{", "\t\tskin = \"a.sm\"", "\t}",
            "\tSoundEvents", "\t{", "\t\tsoundbank = \"a.bank\"", "\t}",
            "\tParticleEffects", "\t{", "\t\tcontinuous_effect = \"root\" \"a.pet\"", "\t}",
            "\tLights", "\t{", "\t\tlight = \"root\" 1 2 3", "\t}",
            "\tScreenShake", "\t{", "\t\tshake = 1", "\t}", "}", "");
        string Cleaned(byte[] bytes) => SyntheticGame.Text(bytes);
        var files = new Dictionary<string, byte[]>
        {
            ["metadata/particles/fire/burn.pet"] = SyntheticGame.Utf16("particles"),
            ["metadata/effects/environment/fog/drift.trl"] = SyntheticGame.Utf16("trail"),
            ["metadata/particles/enviro_effects/labyrinth/trap.pet"] = SyntheticGame.Utf16("kept"),
            ["metadata/effects/microtransactions/aura/glow.pet"] = SyntheticGame.Utf16("shop"),
            ["metadata/effects/microtransactions/aura/glow.epk"] = SyntheticGame.Utf16("shop pack"),
            ["metadata/effects/microtransactions/spells/fireball.pet"] = SyntheticGame.Utf16("shop skill"),
            ["metadata/effects/microtransactions/waypoint/fire/idle.pet"] = SyntheticGame.Utf16("shop waypoint"),
            ["metadata/effects/statusailments/frozen.epk"] = SyntheticGame.Utf16("pack"),
            ["metadata/items/glow.epk"] = SyntheticGame.Utf16("item pack"),
            ["metadata/effects/spells/fireball/fireball.ao"] = SyntheticGame.Utf16(Ao),
            ["metadata/effects/microtransactions/aura/glow.ao"] = SyntheticGame.Utf16(Ao),
            ["metadata/terrain/doodads/torch.ao"] = SyntheticGame.Utf16(Ao),
        };
        using var game = new SyntheticGame(files);

        game.Use(index => PatchRunner.Run(index, [new Particles(), new Effects()], PoeGame.PoE1));
        var after = game.ReadAll();
        byte[] blankParticles = [0xFF, 0xFE, (byte)'0', 0], blankPack = [0xFF, 0xFE];
        Assert.Equal(blankParticles, after["metadata/particles/fire/burn.pet"]);
        Assert.Equal(blankParticles, after["metadata/effects/environment/fog/drift.trl"]); // outside metadata/particles too
        Assert.Equal(blankPack, after["metadata/effects/statusailments/frozen.epk"]);
        foreach (var kept in new[] { "metadata/particles/enviro_effects/labyrinth/trap.pet", "metadata/items/glow.epk",
                     "metadata/effects/microtransactions/aura/glow.pet", "metadata/effects/microtransactions/aura/glow.epk",
                     "metadata/effects/microtransactions/aura/glow.ao", "metadata/terrain/doodads/torch.ao" })
            Assert.Equal(files[kept], after[kept]);

        // An object keeps its mesh and sounds; the blocks that draw effects are left empty.
        var fireball = Cleaned(after["metadata/effects/spells/fireball/fireball.ao"]);
        Assert.Contains("\t\tskin = \"a.sm\"", fireball);
        Assert.Contains("\t\tsoundbank = \"a.bank\"", fireball);
        Assert.Contains("ParticleEffects {}", fireball);
        Assert.Contains("Lights {}", fireball);
        Assert.Contains("ScreenShake {}", fireball);
        Assert.DoesNotContain("a.pet", fireball);

        game.Use(index => PatchRunner.Run(index, [new Mtx()], PoeGame.PoE1));
        after = game.ReadAll();
        Assert.Equal(blankParticles, after["metadata/effects/microtransactions/aura/glow.pet"]);
        Assert.Equal(blankPack, after["metadata/effects/microtransactions/aura/glow.epk"]);
        Assert.Contains("ParticleEffects {}", Cleaned(after["metadata/effects/microtransactions/aura/glow.ao"]));
        Assert.Equal(blankParticles, after["metadata/effects/microtransactions/spells/fireball.pet"]);
        Assert.Equal(files["metadata/effects/microtransactions/waypoint/fire/idle.pet"], after["metadata/effects/microtransactions/waypoint/fire/idle.pet"]);
        Assert.Equal(files["metadata/particles/fire/burn.pet"], after["metadata/particles/fire/burn.pet"]); // Particles is off now
    }

    [Fact]
    public void ColorMods_DefaultsMatchTheCatalog()
    {
        foreach (var game in Enum.GetValues<PoeGame>())
        {
            var catalog = ModLineCatalog.For(game).Select(l => l.Key).ToHashSet();
            if (catalog.Count == 0)
                continue; // catalog not generated yet
            foreach (var d in ModColorDefaults.For(game))
                Assert.True(catalog.Contains(d.Key), $"{game}: default {d.Key} has no catalog line");
            Assert.Equal(catalog.Count, ModLineCatalog.For(game).Count);
        }
    }

    [Fact]
    public void ColorMods_SettingsKeepOnlyChanges()
    {
        var mods = new ColorMods(PoeGame.PoE1);
        Assert.Null(mods.SaveSettings());

        mods.Groups[0].Color = new Rgb(1, 2, 3);
        var key = mods.Lines.First(l => !mods.Choices[l.Key].Enabled).Key;
        mods.Choices[key] = new ModLineChoice(true, ModColorDefaults.Good);
        var saved = mods.SaveSettings()!;

        var loaded = new ColorMods(PoeGame.PoE1);
        loaded.LoadSettings(saved);
        Assert.Equal(new Rgb(1, 2, 3), loaded.Groups[0].Color);
        Assert.Equal(new ModLineChoice(true, ModColorDefaults.Good), loaded.Choices[key]);
    }

    [Fact]
    public void ColorMods_ColorsOnTheFirstStatAndUndoesItsOwnMarkup()
    {
        const string csd =
            "description\r\n\t1 map_monsters_damage_+%\r\n\t1\r\n\t\t# \"{0}% increased Monster Damage\"\r\n\tlang \"German\"\r\n\t1\r\n\t\t# \"{0}% erhoeht\"\r\n" +
            "description\r\n\t1 map_monsters_life_+%\r\n\t1\r\n\t\t# \"<rgb(74,230,58)>{{{0}% more Monster Life}}\"\r\n";
        using var game = new SyntheticGame(new Dictionary<string, byte[]>
        {
            ["metadata/statdescriptions/map_stat_descriptions.csd"] = SyntheticGame.Utf16(csd),
        });
        var mods = new ColorMods(PoeGame.PoE1);
        mods.Choices["map_monsters_damage_+%"] = new ModLineChoice(true, ModColorDefaults.Dangerous);
        mods.Choices["map_monsters_life_+%"] = new ModLineChoice(false, ModColorDefaults.Annoying);

        var result = game.Use(index => PatchRunner.Run(index, [mods], PoeGame.PoE1));
        Assert.Empty(result.PatchesThatFoundNothing);

        var text = SyntheticGame.Text(game.ReadAll()["metadata/statdescriptions/map_stat_descriptions.csd"]);
        Assert.Contains("\"<rgb(209,46,46)>{{{0}% increased Monster Damage}}\"", text);
        Assert.Contains("\"<rgb(209,46,46)>{{{0}% erhoeht}}\"", text);
        Assert.Contains("\"{0}% more Monster Life\"", text);
    }

    [Fact]
    public void Settings_SurviveASaveAndLoad()
    {
        var dir = Path.Combine(Path.GetTempPath(), "poeredux-tests", Guid.NewGuid().ToString("N"));
        AppSettings.FilePath = Path.Combine(dir, "settings.json");
        try
        {
            var patches = PatchCatalog.Create(PoeGame.PoE2);
            ((Camera)patches.First(p => p is Camera)).ZoomLevel = 1.6;
            var settings = new AppSettings { Game = PoeGame.PoE2 };
            settings.For(PoeGame.PoE2).Path = @"C:\Games\Content.ggpk";
            settings.For(PoeGame.PoE2).CaptureFrom(patches, ["camera", "minimap"]);
            settings.Save();

            var loaded = AppSettings.Load();
            Assert.Equal(PoeGame.PoE2, loaded.Game);
            Assert.Equal(@"C:\Games\Content.ggpk", loaded.For(PoeGame.PoE2).Path);
            Assert.Equal(["camera", "minimap"], loaded.For(PoeGame.PoE2).Selected!.Order());
            var fresh = PatchCatalog.Create(PoeGame.PoE2);
            loaded.For(PoeGame.PoE2).ApplyTo(fresh);
            Assert.Equal(1.6, ((Camera)fresh.First(p => p is Camera)).ZoomLevel);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void PatchIds_AreUniquePerGame()
    {
        foreach (var game in Enum.GetValues<PoeGame>())
        {
            var ids = PatchCatalog.Create(game).Select(p => p.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
        }
    }
}
