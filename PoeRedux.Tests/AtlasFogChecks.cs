using PoeRedux.Models;
using PoeRedux.Patches;
using PoeRedux.Services;
using PoeRedux.ViewModels;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

internal static class AtlasFogChecks
{
    public static void Run(string backup, string indexPath)
    {
        static void Check(bool ok, string name)
        {
            if (!ok) throw new Exception(name);
        }
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        using var zip = ZipFile.OpenRead(backup);
        using var input = zip.GetEntry(AtlasFog.GraphPath)!.Open();
        using var memory = new MemoryStream();
        input.CopyTo(memory);
        var original = memory.ToArray();
        var source = Encoding.Unicode.GetString(original);
        var fog = PatchCatalog.Create(PoeGame.PoE2).OfType<AtlasFog>().Single();
        var vm = (AtlasFogViewModel)SettingsViewModel.For(fog, null);
        Check(vm.Summary == "50%" && fog.SaveSettings() == null, "default");
        fog.LoadSettings(JsonNode.Parse("""{"opacityPercent":90}""")!.AsObject());
        Check(vm.OpacityPercent == 50 && AtlasFog.ShaderOpacity(50) == 0.90m, "legacy 90%");
        Check(AtlasFog.ShaderOpacity(0) == 0 && AtlasFog.ShaderOpacity(100) == 1, "endpoints");
        Check(AtlasFog.ShaderOpacity(25) == 0.75m && AtlasFog.ShaderOpacity(75) == 0.96429m, "quarters");
        for (int i = 1; i <= 100; ++i)
            Check(AtlasFog.ShaderOpacity(i) > AtlasFog.ShaderOpacity(i-1), "distinct steps");
        vm.OpacityPercent = 72;
        var copy = new AtlasFog();
        copy.LoadSettings(JsonNode.Parse(fog.SaveSettings()!.ToJsonString())!.AsObject());
        Check(copy.OpacityPercent == 72 && vm.Summary == "72%", "save + load");
        vm.ResetCommand.Execute(null);
        Check(vm.OpacityPercent == 50 && vm.Summary == "50%", "reset");
        Check(AtlasFog.Edit("{}", 35) == null && AtlasFog.Edit("invalid", 35) == null, "invalid input");
        Check(AtlasFog.Edit(source.Replace("CheapSmoothstep", "Unknown"), 35) == null, "unknown graph");

        GameIndex.ReadOnly(indexPath, index =>
        {
            index.ParsePaths();
            var root = index.BuildTree(true);
            var expected = JsonNode.Parse(source.TrimStart('\uFEFF'))!;
            var constant = expected["nodes"]!.AsArray().Single(n =>
                (string)n["type"] == "ConstantFloat" && (int)n["index"] == 13);
            for (int p = 0; p <= 100; p++)
            {
                vm.OpacityPercent = p;
                var plan = new PatchPlan();
                fog.Collect(root, plan);
                var file = plan.Files.Single();
                Check(file.Record.Path == AtlasFog.GraphPath, "only Atlas graph");
                var result = file.Apply(original);
                if (p == 100)
                {
                    Check(result == null, "100% untouched");
                    continue;
                }
                var actual = Encoding.Unicode.GetString(result!);
                constant["parameters"][0]["value"] = AtlasFog.ShaderOpacity(p);
                Check(JsonNode.DeepEquals(expected, JsonNode.Parse(actual.TrimStart('\uFEFF'))), $"graph at {p}%");
                Check(actual[0] == '\uFEFF' && file.Apply(original)!.SequenceEqual(result), "BOM and repeat");
                if (p == 50) Console.WriteLine($"50%: {original.Length} -> {result.Length} bytes");
            }
            return true;
        });
        Console.WriteLine("PASS Atlas Fog: settings, reset, unsupported input, 101 positions, read-only game index.");
    }
}
