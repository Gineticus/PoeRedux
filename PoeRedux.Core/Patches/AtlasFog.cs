using LibBundle3.Nodes;
using PoeRedux.Helpers;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PoeRedux.Patches;

public class AtlasFog : IPatch, IPatchSettings
{
    public const int DefaultOpacity = 50;
    internal const string GraphPath = "metadata/materials/environment/worldmap/worldmap_fogofwar.fxgraph";
    public string Id => "atlas-fog";
    public string Name => "Atlas Fog";
    public string Description => "Unexplored areas";

    public int OpacityPercent
    {
        get;
        set => field = Math.Clamp(value, 0, 100);
    } = DefaultOpacity;

    public JsonObject? SaveSettings() => OpacityPercent == DefaultOpacity
        ? null : new JsonObject { ["strengthPercent"] = OpacityPercent };

    public void LoadSettings(JsonObject settings)
    {
        ResetSettings();
        if (settings["strengthPercent"] is JsonValue value && value.TryGetValue<int>(out var percent))
            OpacityPercent = percent;
        else if (settings["opacityPercent"] is JsonValue legacy && legacy.TryGetValue<int>(out var raw))
        {
            // The first release stored the shader coefficient in whole percent.
            raw = Math.Clamp(raw, 0, 100);
            OpacityPercent = (int)Math.Round(100m * raw / (900 - 8 * raw));
        }
    }

    public void ResetSettings() => OpacityPercent = DefaultOpacity;

    // Expand the useful high-opacity range. Midpoint reproduces the tested 0.90.
    internal static decimal ShaderOpacity(int strength) =>
        Math.Round(9m * strength / (100 + 8 * strength), 5);

    public void Collect(DirectoryNode root, PatchPlan plan)
    {
        int percent = OpacityPercent;
        if (GameTree.FindFile(root, GraphPath) is { } file)
            plan.Add(file, Utf16.Edit(text => Edit(text, percent)));
    }

    // Match the exploration mask, not the lower faction and Delirium layers.
    // If GGG rewires the graph, let Redux report an unmatched patch.
    internal static string? Edit(string text, int percent)
    {
        if (percent is < 0 or >= 100) return null;
        try
        {
            using var doc = JsonDocument.Parse(text.TrimStart('\uFEFF'));
            var graph = doc.RootElement;
            if (graph.GetProperty("version").GetInt32() != 6 ||
                graph.GetProperty("overriden_blend_mode").GetString() != "ForegroundAlphaBlend")
                return null;

            static bool Is(JsonElement item, string type, int index) =>
                item.GetProperty("type").ValueEquals(type) && item.GetProperty("index").GetInt32() == index;

            var nodes = graph.GetProperty("nodes").EnumerateArray();
            var links = graph.GetProperty("links").EnumerateArray();
            bool Feeds(string type, int index, string output, string target, int slot, string input, string? channel = null)
            {
                var link = links.Single(e => Is(e.GetProperty("src"), type, index) &&
                    e.GetProperty("src").GetProperty("variable").ValueEquals(output));
                var dst = link.GetProperty("dst");
                return Is(dst, target, slot) && dst.GetProperty("variable").ValueEquals(input) &&
                    (dst.TryGetProperty("swizzle", out var swizzle) ? swizzle.GetString() : null) == channel;
            }

            if (!Feeds("WorldMap::FogOfWar", 2, "fow", "OneMinus", 1, "input") ||
                !Feeds("OneMinus", 1, "output", "CheapSmoothstep", 11, "value") ||
                !Feeds("CheapSmoothstep", 11, "output", "OneMinus", 2, "input") ||
                !Feeds("OneMinus", 2, "output", "Multiply", 31, "b") ||
                !Feeds("ConstantFloat", 13, "output", "Multiply", 31, "a") ||
                !Feeds("Multiply", 31, "output", "BlendOver", 0, "top_layer", "w") ||
                !Feeds("BlendOver", 0, "color", "AlbedoColor", 0, "input"))
                return null;

            // Preserve every other byte, including precision, whitespace and line endings.
            var node = nodes.Single(n => Is(n, "ConstantFloat", 13));
            var parameter = node.GetProperty("parameters").EnumerateArray().Single();
            var value = parameter.GetProperty("value");
            if (value.GetDouble() != 1 || parameter.EnumerateObject().Count() != 1) return null;
            string raw = node.GetRawText();
            int start = text.IndexOf(raw, StringComparison.Ordinal);
            if (start < 0 || start != text.LastIndexOf(raw, StringComparison.Ordinal)) return null;
            string token = parameter.GetRawText();
            int offset = raw.IndexOf(token, StringComparison.Ordinal);
            if (offset < 0 || offset != raw.LastIndexOf(token, StringComparison.Ordinal)) return null;
            string number = value.GetRawText();
            int at = start + offset + token.LastIndexOf(number, StringComparison.Ordinal);
            string opacity = ShaderOpacity(percent).ToString("0.0####", CultureInfo.InvariantCulture);
            return text[..at] + opacity + text[(at + number.Length)..];
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
