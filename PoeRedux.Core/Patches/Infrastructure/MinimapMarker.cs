using PoeRedux.Helpers;

namespace PoeRedux.Patches;

internal static class MinimapMarker
{
    internal const string Type = "Metadata/PoeRedux/MinimapMarker";
    private const string MarkerTemplate = """
        version 3
        extends "nothing"

        Positioned
        {
            object_size = 0
            blocking = false
        }

        MinimapIcon
        {
            view_distance = "9999"
        }
        """;

    internal static void Register(PatchPlan plan) =>
        plan.AddObject(Type, Utf16.WithBom(MarkerTemplate + "\r\n"));
}
