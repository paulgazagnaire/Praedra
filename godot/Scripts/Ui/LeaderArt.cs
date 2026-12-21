using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer;

/// <summary>
/// The leaders' pictures from Paul's Paper components (LeaderIllustration in CardLeader, frame fleet-new-frame-1-new-colors, 2026-12-18): a
/// portrait drawn over a background that says where the leader is. Pixel data in art/leaders/leader-pictures.json, never an image file
/// (pictures are drawn in code, Paul 2026-11-18). A leader with no portrait there keeps their drawn sprite. Screens only.
/// </summary>
public static class LeaderArt
{
    /// <summary>Where the leader is, as the background behind them (Paul 2026-12-18: the ship window on board a ship or in a fleet, the city
    /// on the ground at a system, the office on a post such as General; 2026-12-19: the hospital while injured; the Hand's interview cell while captured). None = the portrait alone.</summary>
    public enum Setting { None, ShipWindow, ShipWindowMoving, City, Office, Hospital, Captured }

    public const int W = 120, H = 72;
    // Paul's shade: the bottom 32 of the 72 rows, black from 0 at its top to 60% at the bottom edge (CardLeader passes 60), between the
    // background and the portrait, so it never darkens the leader
    const int ShadeTop = 40, ShadePercent = 60;
    const string File = "res://art/leaders/leader-pictures.json";
    const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    sealed record Pic(Color[] Pal, string Rows);
    static Dictionary<string, Pic> _leaders, _settings;
    static readonly Dictionary<(string, Setting), Texture2D> _made = new();

    static void Load()
    {
        if (_leaders != null) return;
        _leaders = new(StringComparer.Ordinal); _settings = new(StringComparer.Ordinal);
        if (!FileAccess.FileExists(File)) { GD.PushWarning("Leader pictures missing: " + File); return; }
        var root = Json.ParseString(FileAccess.GetFileAsString(File)).AsGodotDictionary();
        foreach (var (part, into) in new[] { ("leader", _leaders), ("setting", _settings) })
            foreach (var (k, v) in root[part].AsGodotDictionary())
            {
                var d = v.AsGodotDictionary();
                if (d["w"].AsInt32() != W || d["h"].AsInt32() != H) { GD.PushWarning($"Leader picture {k} is not {W}x{H}"); continue; }
                into[k.AsString()] = new Pic(d["pal"].AsGodotArray().Select(c => new Color(c.AsString())).ToArray(), d["rows"].AsString());
            }
    }

    /// <summary>The picture's key for a leader's name: its letters and digits ("Colonel 8812" = Colonel8812, "The Chair" = TheChair).</summary>
    public static string KeyOf(string name)
    {
        string key = name == null ? "" : new string(name.Where(char.IsLetterOrDigit).ToArray());
        return Aliases.TryGetValue(key, out var a) ? a : key;
    }

    /// <summary>Leaders whose portrait Paul keyed by another name: Eighty-Eight is Colonel 8812, his Tranche number (Lore Master 2026-12-18,
    /// 03-hand-roster.md: "Called 'Eighty-Eight'. No name.").
    /// Tavi and Oti became Tavi Varsk and Oti Varsk (Paul 2026-12-21, Lore Master: the same refugee barge); their pictures carry the new
    /// names, and the old names point at them until the character data is renamed (Dev lead), so neither order of merging loses them.</summary>
    static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
        { ["EightyEight"] = "Colonel8812", ["Tavi"] = "TaviVarsk", ["Oti"] = "OtiVarsk" };

    public static bool Has(string name) { Load(); return _leaders.ContainsKey(KeyOf(name)); }

    /// <summary>Every portrait's key, sorted (the playtest checks each one belongs to a leader).</summary>
    public static IReadOnlyList<string> Keys { get { Load(); return _leaders.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(); } }

    /// <summary>The leader on that background, 120 x 72, to be drawn at whole multiples with nearest filtering; null with no portrait.</summary>
    public static Texture2D For(string name, Setting setting)
    {
        Load();
        string key = KeyOf(name);
        if (!_leaders.TryGetValue(key, out var face)) return null;
        if (_made.TryGetValue((key, setting), out var t)) return t;
        var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
        if (setting != Setting.None && _settings.TryGetValue(setting.ToString(), out var bg))
        {
            Paint(img, bg);
            for (int y = ShadeTop; y < H; y++)
            {
                float a = ShadePercent / 100f * (y - ShadeTop + 0.5f) / (H - ShadeTop);   // linear, black over the background
                for (int x = 0; x < W; x++) { var c = img.GetPixel(x, y); img.SetPixel(x, y, new Color(c.R * (1 - a), c.G * (1 - a), c.B * (1 - a), c.A)); }
            }
        }
        Paint(img, face);
        return _made[(key, setting)] = ImageTexture.CreateFromImage(img);
    }

    /// <summary>Run-length rows: a palette letter and an optional run length, '_' leaves the pixels as they are, '/' starts the next row.</summary>
    static void Paint(Image img, Pic p)
    {
        var rows = p.Rows.Split('/');
        for (int y = 0; y < rows.Length && y < H; y++)
        {
            string r = rows[y]; int x = 0, i = 0;
            while (i < r.Length && x < W)
            {
                char ch = r[i++]; int n = 0;
                while (i < r.Length && char.IsDigit(r[i])) n = n * 10 + (r[i++] - '0');
                if (n == 0) n = 1;
                if (ch != '_')
                {
                    int k = Letters.IndexOf(ch);
                    if (k >= 0 && k < p.Pal.Length) for (int j = 0; j < n && x + j < W; j++) img.SetPixel(x + j, y, p.Pal[k]);
                }
                x += n;
            }
        }
    }
}
