using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
namespace PraedraViewer;

/// <summary>
/// For our own check (`-- --shader-check`): does every shader compile? It takes each one there is, as it stands and once with each of its switches, also those that no battle and no page of the other checks happens to use. The engine
/// writes SHADER ERROR and goes on, and the thing is drawn plain or not at all (2026-12-28: a line inside an #if that belonged outside; ordinary ships broke, wrecks did not). Without a screen the engine does not compile: it needs one.
/// </summary>
public static partial class ShaderCheck
{
    [GeneratedRegex(@"^\s*#\s*(?:if|ifdef|ifndef|elif)\b(.*)$", RegexOptions.Multiline)] private static partial Regex Asks();
    [GeneratedRegex(@"\b[A-Z][A-Z0-9_]+\b")] private static partial Regex Name();
    [GeneratedRegex(@"^\s*#\s*define\s+(\w+)", RegexOptions.Multiline)] private static partial Regex Sets(); // what the shader sets by itself is no switch
    [GeneratedRegex(@"^\s*#include\s+""([^""]+)""", RegexOptions.Multiline)] private static partial Regex Takes();
    [GeneratedRegex(@"^\s*(?:instance\s+|global\s+)?uniform\s", RegexOptions.Multiline)] private static partial Regex Uniform();

    /// <summary>What is never used alone: a ring that people have built stands only round a real world.</summary>
    static readonly Dictionary<string, string> Needs = new(StringComparer.Ordinal) { ["BAND"] = "HOME" };
    /// <summary>What is used together, beside each switch alone.</summary>
    static readonly (string File, string With)[] Together = { ("space_hull", "WAR WRECK"), ("space_hull", "NO_SHADE WAR"), ("space_hull", "NO_SHADE WAR WRECK"), ("space_lit", "WAR WRECK"), ("space_clouds", "NO_DOTS NO_FIRE_LIGHT WHITE"), ("space_planet", "HOME RING"), ("space_planet", "AIR CLOUDS HOME RING") };

    public static int Run()
    {
        var files = new List<string>(); Look("res://", files); files.Sort(StringComparer.Ordinal); int tried = 0, bad = 0;
        foreach (string file in files)
        {
            var whole = GD.Load<Shader>(file); string code = whole.Code, folder = file[..(file.LastIndexOf('/') + 1)];
            // a switch counts when it is asked for here or in a file that is taken in
            string all = code + string.Concat(Takes().Matches(code).Select(m => m.Groups[1].Value).Select(p => GD.Load<ShaderInclude>(p.StartsWith("res://", StringComparison.Ordinal) ? p : folder + p)?.Code ?? ""));
            var switches = Asks().Matches(all).SelectMany(m => Name().Matches(m.Groups[1].Value.Split("//")[0])).Select(m => m.Value).Where(n => !n.Contains("RENDERER") && !Sets().Matches(all).Any(m => m.Groups[1].Value == n)).Distinct().Order(StringComparer.Ordinal).Select(n => Needs.TryGetValue(n, out string other) ? n + " " + other : n)
                .Concat(Together.Where(t => file.EndsWith("/" + t.File + ".gdshader", StringComparison.Ordinal)).Select(t => t.With)).ToList();
            int at = code.IndexOf('\n', code.IndexOf("shader_type", StringComparison.Ordinal)) + 1; bool asks = Uniform().IsMatch(code);
            foreach (string with in switches.Prepend(""))
            {
                var s = with == "" ? whole : new Shader { Code = code.Insert(at, string.Concat(with.Split(' ').Select(w => $"#define {w}\n"))) }; tried++;
                if (!asks || s.GetShaderUniformList().Count > 0) continue; // one that does not compile has none
                bad++; GD.Print($"no  {file}{(with == "" ? "" : " with " + with)} does not compile");
            }
        }
        Main.Drain(); // the engine still works on them; what it finds wrong then it writes down as well
        GD.Print(bad == 0 && files.Count > 0 ? $"ok  every shader compiles: {files.Count} files, {tried} ways" : $"no  {bad} of {tried} ways of {files.Count} shaders do not compile");
        return bad == 0 && files.Count > 0 ? 0 : 1;
    }

    static void Look(string folder, List<string> files)
    {
        foreach (string d in DirAccess.GetDirectoriesAt(folder)) if (!d.StartsWith('.')) Look(folder + d + "/", files);
        foreach (string f in DirAccess.GetFilesAt(folder)) { string name = f.TrimSuffix(".remap"); if (name.EndsWith(".gdshader", StringComparison.Ordinal)) files.Add(folder + name); }
    }
}
