using LibBundle3.Nodes;
using PoeRedux.Helpers;
using PoeRedux.Patches.ModColors;
using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PoeRedux.Patches;

/// <summary>
/// Reveals the minimap and sets its colors by editing two shaders. Each edit matches a whole statement
/// rather than the shipped numbers, so it also matches a file that an earlier apply already changed.
/// </summary>
public class Minimap : IPatch, IPatchSettings
{
    public static readonly Rgb DefaultBoundaryColor = new(0, 128, 255);
    private const double ShaderBoundaryAlpha = 0.5;
    public const double DefaultBoundaryOpacity = ShaderBoundaryAlpha;
    public static readonly Rgb DefaultWalkableColor = new(0, 0, 0);
    public const double DefaultWalkableOpacity = 0.1;
    public static readonly Rgb DefaultEdgeColor = new(255, 255, 255);
    public const double DefaultEdgeOpacity = 0.1;

    // The shader works in linear HDR. The edge color it ships with is far above 1, and that overbright is what
    // makes walls stand out from the fill, so the chosen edge color is multiplied by this.
    public const double EdgeGain = 12.0;

    private const string FullyRevealed = "res_color = float4(1.0f, 0.0f, 0.0f, 1.0f);";
    private const string Blue = "float4(0.0f, 0.5f, 1.0f, 0.5f)";
    private static readonly Regex BoundaryTint = new(
        @"(walkability_map_color = lerp\(walkability_map_color \* float4\([^;]*?visibility\), )[^;]+?, (?:[0-9.]+f \* )?(?=pow\(saturate\(unexplored_edge\))");
    private static readonly Regex FloorLine = new(@"[ \t]*res_color = max\(res_color, [0-9.]+f\);", RegexOptions.Compiled);
    private static readonly Regex WalkableColorStatement = new(@"float4 walkable_color = float4\([^;]*\);", RegexOptions.Compiled);
    private static readonly Regex EdgeLerpStatement =
        new(@"float4 walkability_map_color = lerp\(walkable_color, float4\([^)]*\), walkable_to_edge_ratio\);", RegexOptions.Compiled);

    public string Id => "minimap";
    public string Name => "Minimap";
    public string Description => "Whole minimap from the start";

    public Rgb BoundaryColor { get; set; } = DefaultBoundaryColor;
    public double BoundaryOpacity { get; set; } = DefaultBoundaryOpacity;

    /// <summary>Fill of the walkable area.</summary>
    public Rgb WalkableColor { get; set; } = DefaultWalkableColor;
    public double WalkableOpacity { get; set; } = DefaultWalkableOpacity;

    /// <summary>Color the fill turns into at walls and edges.</summary>
    public Rgb EdgeColor { get; set; } = DefaultEdgeColor;
    public double EdgeOpacity { get; set; } = DefaultEdgeOpacity;

    public bool IsDefault =>
        BoundaryColor == DefaultBoundaryColor && BoundaryOpacity == DefaultBoundaryOpacity &&
        WalkableColor == DefaultWalkableColor && WalkableOpacity == DefaultWalkableOpacity &&
        EdgeColor == DefaultEdgeColor && EdgeOpacity == DefaultEdgeOpacity;

    public void Collect(DirectoryNode root, PatchPlan plan)
    {
        if (GameTree.FindFile(root, "shaders/minimap_visibility_pixel.hlsl") is { } visibility)
            plan.Add(visibility, Ascii(RevealFloor));

        if (GameTree.FindFile(root, "shaders/minimap_blending_pixel.hlsl") is not { } blending)
            return;

        var fill = Color(WalkableColor, 1.0, WalkableOpacity);
        var edge = Color(EdgeColor, EdgeGain, EdgeOpacity);
        // Below the game's default alpha, fade the tint by reducing the lerp weight.
        var opacity = Math.Clamp(BoundaryOpacity, 0, 1);
        var alpha = Math.Max(opacity, ShaderBoundaryAlpha);
        var weight = opacity < ShaderBoundaryAlpha ? $"{Number(opacity / ShaderBoundaryAlpha)}f * " : "";
        var tint = BoundaryColor == DefaultBoundaryColor
            ? $"float4(0.0f, 0.5f, 1.0f, {Number(alpha)}f)"
            : Color(BoundaryColor, 1, alpha);

        plan.Add(blending, Ascii(text => Recolor(text, fill, edge, tint, weight)));
    }

    /// <summary>
    /// Adds a floor to the visibility value right after the fully revealed assignment. That line sits in an if
    /// without braces, so the floor is outside the if and applies to every pixel.
    /// </summary>
    internal static string? RevealFloor(string text)
    {
        const string line = "\tres_color = max(res_color, 0.18f);";
        if (FloorLine.Match(text) is { Success: true } existing)
            return text.Replace(existing.Value, line, StringComparison.Ordinal);

        var index = text.IndexOf(FullyRevealed, StringComparison.Ordinal);
        if (index < 0)
            return null;
        var end = text.IndexOf('\n', index);
        if (end < 0)
            return text + (text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n") + line;
        var newline = text[end - 1] == '\r' ? "\r\n" : "\n";
        return text.Insert(end + 1, line + newline);
    }

    internal static string? Recolor(string text, string fill, string edge, string tint = Blue, string weight = "")
    {
        if (!WalkableColorStatement.IsMatch(text) || !EdgeLerpStatement.IsMatch(text))
            return null;
        text = WalkableColorStatement.Replace(text, $"float4 walkable_color = {fill};", 1);
        text = BoundaryTint.Replace(text, $"$1{tint}, {weight}", 1);
        return EdgeLerpStatement.Replace(text, $"float4 walkability_map_color = lerp(walkable_color, {edge}, walkable_to_edge_ratio);", 1);
    }

    private static FileTransform Ascii(Func<string, string?> edit) => bytes =>
        edit(Encoding.ASCII.GetString(bytes)) is { } result ? Encoding.ASCII.GetBytes(result) : null;

    private static string Color(Rgb rgb, double gain, double opacity) =>
        $"float4({Number(rgb.R / 255.0 * gain)}f, {Number(rgb.G / 255.0 * gain)}f, {Number(rgb.B / 255.0 * gain)}f, {Number(Math.Clamp(opacity, 0, 1))}f)";

    // Always a decimal point and at least one decimal: "1" or "1,5" would not compile in the shader.
    private static string Number(double value) => value.ToString("0.0####", CultureInfo.InvariantCulture);

    public JsonObject? SaveSettings()
    {
        if (IsDefault)
            return null;
        var settings = new JsonObject();
        if (BoundaryColor != DefaultBoundaryColor) settings["boundaryColor"] = BoundaryColor.Hex;
        if (BoundaryOpacity != DefaultBoundaryOpacity) settings["boundaryOpacity"] = BoundaryOpacity;
        if (WalkableColor != DefaultWalkableColor) settings["walkableColor"] = WalkableColor.Hex;
        if (WalkableOpacity != DefaultWalkableOpacity) settings["walkableOpacity"] = WalkableOpacity;
        if (EdgeColor != DefaultEdgeColor) settings["edgeColor"] = EdgeColor.Hex;
        if (EdgeOpacity != DefaultEdgeOpacity) settings["edgeOpacity"] = EdgeOpacity;
        return settings;
    }

    public void LoadSettings(JsonObject settings)
    {
        ResetSettings();
        BoundaryOpacity = ReadFraction(settings, "boundaryOpacity") ?? BoundaryOpacity;
        if (settings["boundaryColor"] is JsonValue b && b.TryGetValue<string>(out var bHex) && Rgb.TryParse(bHex, out var bRgb))
            BoundaryColor = bRgb;
        WalkableOpacity = ReadFraction(settings, "walkableOpacity") ?? WalkableOpacity;
        EdgeOpacity = ReadFraction(settings, "edgeOpacity") ?? EdgeOpacity;
        if (settings["walkableColor"] is JsonValue w && w.TryGetValue<string>(out var wHex) && Rgb.TryParse(wHex, out var wRgb))
            WalkableColor = wRgb;
        if (settings["edgeColor"] is JsonValue e && e.TryGetValue<string>(out var eHex) && Rgb.TryParse(eHex, out var eRgb))
            EdgeColor = eRgb;
    }

    public void ResetSettings()
    {
        BoundaryColor = DefaultBoundaryColor;
        BoundaryOpacity = DefaultBoundaryOpacity;
        WalkableColor = DefaultWalkableColor;
        WalkableOpacity = DefaultWalkableOpacity;
        EdgeColor = DefaultEdgeColor;
        EdgeOpacity = DefaultEdgeOpacity;
    }

    private static double? ReadFraction(JsonObject settings, string name) =>
        settings[name] is JsonValue v && v.TryGetValue<double>(out var d) && d is >= 0 and <= 1 ? d : null;
}
