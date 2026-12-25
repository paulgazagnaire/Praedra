using System.Collections.Concurrent;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The engine's names, each made once and kept. `material.SetShaderParameter("now", …)` makes a new name out of the text every time and throws it away again, thousands a second in a battle:
/// rubbish for the sweep, and Godot 4.7.1 can damage memory while such a name is thrown away (69-the-big-night, the sudden death of the game).
/// </summary>
public static class SpaceNames
{
    static readonly ConcurrentDictionary<string, StringName> _all = new(System.StringComparer.Ordinal);
    public static StringName Of(string name) => _all.GetOrAdd(name, static n => new StringName(n));
    /// <summary>SetShaderParameter with a name that is kept.</summary>
    public static void Put(this ShaderMaterial m, string name, Variant value) => m.SetShaderParameter(Of(name), value);
}
