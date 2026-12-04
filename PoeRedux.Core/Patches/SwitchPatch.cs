using System.Text.Json.Nodes;

namespace PoeRedux.Patches;

/// <summary>One part of a patch that can be turned off on its own.</summary>
/// <param name="Id">Stable key for saved settings.</param>
/// <param name="Name">What the player sees in game, such as "Fog".</param>
/// <param name="OnByDefault">False for a switch that starts off.</param>
public sealed record PatchSwitch(string Id, string Name, Func<string, string> Edit, bool OnByDefault = true);

/// <summary>
/// A patch made of independent switches, on by default unless a switch says otherwise. The settings store only the
/// switches that differ from their defaults, so a switch added in a later version starts at its default.
/// </summary>
public abstract class SwitchPatch : IPatch, IPatchSettings
{
    public abstract string Id { get; }
    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract PatchGroup Group { get; }
    public abstract IReadOnlyList<PatchSwitch> Switches { get; }

    /// <summary>What a switch that is on does, shown above the switches.</summary>
    public virtual string SwitchHeader => "Removed";

    /// <summary>Ids of the switches turned off. Starts with the switches that are off by default.</summary>
    public HashSet<string> Off => field ??= DefaultOff();

    public IEnumerable<PatchSwitch> OnSwitches => Switches.Where(s => !Off.Contains(s.Id));

    public abstract void Collect(LibBundle3.Nodes.DirectoryNode root, PatchPlan plan);

    /// <summary>The text after every switch that is on has edited it.</summary>
    protected string ApplySwitches(string text) => OnSwitches.Aggregate(text, (current, s) => s.Edit(current));

    private HashSet<string> DefaultOff() =>
        new(Switches.Where(s => !s.OnByDefault).Select(s => s.Id), StringComparer.Ordinal);

    public virtual JsonObject? SaveSettings()
    {
        var off = Switches.Where(s => s.OnByDefault && Off.Contains(s.Id)).Select(s => (JsonNode?)s.Id).ToArray();
        var on = Switches.Where(s => !s.OnByDefault && !Off.Contains(s.Id)).Select(s => (JsonNode?)s.Id).ToArray();
        if (off.Length == 0 && on.Length == 0)
            return null;
        var settings = new JsonObject();
        if (off.Length > 0)
            settings["off"] = new JsonArray(off);
        if (on.Length > 0)
            settings["on"] = new JsonArray(on);
        return settings;
    }

    public virtual void LoadSettings(JsonObject settings)
    {
        ResetSettings();
        var known = Switches.ToDictionary(s => s.Id, StringComparer.Ordinal);
        foreach (var id in Ids(settings["off"]))
        {
            if (known.TryGetValue(id, out var s) && s.OnByDefault)
                Off.Add(id);
        }
        foreach (var id in Ids(settings["on"]))
        {
            if (known.TryGetValue(id, out var s) && !s.OnByDefault)
                Off.Remove(id);
        }
    }

    private static IEnumerable<string> Ids(JsonNode? node) =>
        node is JsonArray array
            ? array.OfType<JsonValue>().Select(v => v.TryGetValue<string>(out var id) ? id : null).OfType<string>()
            : [];

    public virtual void ResetSettings()
    {
        Off.Clear();
        Off.UnionWith(DefaultOff());
    }
}
