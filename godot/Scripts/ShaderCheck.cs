using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using PraedraViewer.Battle;
using PraedraViewer.Battle.Space;
namespace PraedraViewer;

/// <summary>
/// For our own check (`-- --shader-check`): does every shader compile? It takes each one there is, as it stands, once with each of its switches, with those the game uses together, and what is put together in C#; also those that no battle and no page of the other checks happens to use. The engine
/// writes SHADER ERROR and goes on, and the thing is drawn plain or not at all (2026-12-28: a line inside an #if that belonged outside; ordinary ships broke, wrecks did not). Without a screen the engine does not compile: it needs one.
/// </summary>
public static partial class ShaderCheck
{
    [GeneratedRegex(@"^\s*#\s*(?:if|ifdef|ifndef|elif)\b(.*)$", RegexOptions.Multiline)] private static partial Regex Asks();
    [GeneratedRegex(@"\b[A-Z][A-Z0-9_]+\b")] private static partial Regex Name();
    [GeneratedRegex(@"^\s*#\s*define\s+(\w+)", RegexOptions.Multiline)] private static partial Regex Sets(); // what the shader sets by itself is no switch
    [GeneratedRegex(@"^\s*#include\s+""([^""]+)""", RegexOptions.Multiline)] private static partial Regex Takes();

    /// <summary>What is never used alone: a ring that people have built stands only round a real world.</summary>
    static readonly Dictionary<string, string> Needs = new(StringComparer.Ordinal) { ["BAND"] = "HOME" };
    /// <summary>What is used together, beside each switch alone.</summary>
    static readonly (string File, string With)[] Together = { ("space_hull", "WAR WRECK"), ("space_hull", "NO_SHADE WAR"), ("space_hull", "NO_SHADE WAR WRECK"), ("space_lit", "WAR WRECK"), ("space_clouds", "NO_DOTS NO_FIRE_LIGHT WHITE"), ("space_built", "DEEP BEHIND"), ("space_crust", "DEEP BEHIND") };

    /// <summary>The kinds of planets, each with every two of what may lie on or round it (SpaceBackdrop). In a battle they are always drawn small, with BEHIND (SpaceBehind).</summary>
    static IEnumerable<string> Planets()
    {
        string[] more = ["CLOUDS", "RING", "AIR", "SHONE", "STRUCK"];
        foreach (string kind in new[] { "", "HOME", "HOME BAND", "HOME BLOWN", "LAVA", "BARE", "BARE ROUND", "OWN_DAY" })
        {
            yield return kind; yield return string.Join(' ', more.Prepend(kind)).Trim();
            for (int i = 0; i < more.Length; i++) for (int j = i; j < more.Length; j++) yield return $"{kind} {(i == j ? more[i] : more[i] + " " + more[j])}".Trim();
        }
    }
    /// <summary>What the stones of every place are made of.</summary>
    static IEnumerable<string> Stones() => SpaceMap.All.SelectMany(m => m.Bodies().Select(b => SpaceBodies.How(b.Stuff, b.Look ?? BodyLook.Of(b.Stuff))).Concat(m.Strewn().Select(s => SpaceBodies.How(s.Stuff, s.Look ?? BodyLook.Of(s.Stuff), SpaceBodies.Many(s))))).Select(how => string.Join(' ', how));

    /// <summary>Whatever is no file, but put together in C#.</summary>
    static IEnumerable<(string Name, Shader Shader)> Made()
    {
        foreach (var (name, s) in SpaceSkin.Ways()) yield return ("SpaceSkin " + name, s);
        yield return ("SpaceInk over", SpaceInk.Over()); foreach (string line in new[] { "space_line", "space_word" }) yield return ("SpaceLines behind " + line, SpaceLines.Behind(line));
        yield return ("TacticalScreen sky", TacticalScreen.SkyShader()); foreach (bool add in new[] { false, true }) yield return ("TacticalScreen puff" + (add ? " that glows" : ""), TacticalScreen.PuffShader(add));
        const string parts = "CHMROXA"; foreach (string key in new[] { "D", "GD", "GCHD", "GMD" }.Concat(from a in parts from b in parts where a <= b select a == b ? $"{a}D" : $"{a}{b}D")) yield return ("PlanetLive " + key, PlanetLive.Variant(key));
    }

    public static int Run() { try { return Try(); } catch (Exception e) { GD.Print("no  the check itself broke: " + e); return 1; } }

    static int Try()
    {
        var files = new List<string>(); Look("res://", files); files.Sort(StringComparer.Ordinal); int tried = 0, bad = 0;
        // One that does not compile has no uniforms, and only who asks for them makes the engine compile it. So each gets one of ours: a shader without any of its own was called good whatever stood in it (the critic of 28 December).
        void Good(string code, string name)
        {
            int at = code.IndexOf('\n', code.IndexOf("shader_type", StringComparison.Ordinal)) + 1; var s = new Shader { Code = code.Insert(at, "uniform float asked_by_the_check;\n") }; tried++;
            if (s.GetShaderUniformList().Count == 0) { bad++; GD.Print($"no  {name} does not compile"); }
        }
        foreach (string file in files)
        {
            string code = GD.Load<Shader>(file).Code, all = With(code, file, new(StringComparer.Ordinal)), own = file[(file.LastIndexOf('/') + 1)..^".gdshader".Length];
            // a switch counts when it is asked for here or in a file that is taken in, by this one or by one of those
            var switches = Asks().Matches(all).SelectMany(m => Name().Matches(m.Groups[1].Value.Split("//")[0])).Select(m => m.Value).Where(n => !n.Contains("RENDERER") && !Sets().Matches(all).Any(m => m.Groups[1].Value == n)).Distinct().Order(StringComparer.Ordinal).Select(n => Needs.TryGetValue(n, out string other) ? n + " " + other : n).ToList();
            var ways = switches.Concat(Together.Where(t => t.File == own).Select(t => t.With)).Concat(own switch { "space_planet" => Planets().Select(w => w + " BEHIND"), "space_body" => Stones(), _ => [] }).Prepend("").ToList();
            int first = code.IndexOf('\n', code.IndexOf("shader_type", StringComparison.Ordinal)) + 1;
            foreach (string with in ways.Distinct()) Good(with == "" ? code : code.Insert(first, string.Concat(with.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => $"#define {w}\n"))), with == "" ? file : file + " with " + with);
        }
        foreach (var (name, s) in Made()) Good(s.Code, name);
        Main.Drain(); // the engine still works on them; what it finds wrong then it writes down as well
        GD.Print(bad == 0 && files.Count > 0 ? $"ok  every shader compiles: {files.Count} files, {tried} ways" : $"no  {bad} of {tried} ways of {files.Count} shaders do not compile");
        return bad == 0 && files.Count > 0 ? 0 : 1;
    }

    /// <summary>The text of a shader with all it takes in, and what that takes in.</summary>
    static string With(string code, string file, HashSet<string> seen)
    {
        string folder = file[..(file.LastIndexOf('/') + 1)]; var all = new System.Text.StringBuilder(code);
        foreach (string p in Takes().Matches(code).Select(m => m.Groups[1].Value).Select(p => p.StartsWith("res://", StringComparison.Ordinal) ? p : folder + p)) if (seen.Add(p)) all.Append('\n').Append(With(GD.Load<ShaderInclude>(p)?.Code ?? "", p, seen));
        return all.ToString();
    }

    static void Look(string folder, List<string> files)
    {
        foreach (string d in DirAccess.GetDirectoriesAt(folder)) if (!d.StartsWith('.')) Look(folder + d + "/", files);
        foreach (string f in DirAccess.GetFilesAt(folder)) { string name = f.TrimSuffix(".remap"); if (name.EndsWith(".gdshader", StringComparison.Ordinal)) files.Add(folder + name); }
    }
}
