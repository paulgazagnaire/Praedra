using System;
using System.Linq;
using System.Text.Json;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The old wrecks on a chart (order 108): what they are for whoever plans, cover, so they stand up and throw a shadow as the stones do; and since each is two torn pieces with ribs, in the grey of burnt and frosted metal,
/// nobody takes them for a stone or for a ship.
/// </summary>
public static partial class SpaceChart
{
    /// <summary>One of the two pieces of an old wreck: its middle, which way it points in degrees, its size, all in metres as the rules have it; Torn: 1 it was torn off ahead, -1 behind, 0 along its side.</summary>
    public readonly record struct Hulk(Vector2 At, float Nose, float Length, float Width, int Torn);

    const byte Deck = 1, Rib = 2; static readonly Color[] Burnt = Ramp(new Color(0.74f, 0.79f, 0.84f), [0.12f, 0.30f, 0.52f, 0.76f, 1.0f, 1.3f]);

    /// <summary>The pieces of all old wrecks that lie in this battle.</summary>
    public static Hulk[] Hulks(Rules.SpaceScene scene, Rules.SpaceData rules) => scene == null ? [] : [.. scene.Rocks.Where(r => r.Size == "wreck").SelectMany(r =>
    {
        using var look = JsonDocument.Parse(r.Look); var c = rules[look.RootElement.GetProperty("wreck").GetString()]; float at = look.RootElement.GetProperty("break").GetInt32(), length = c.LengthMm / 1000f, width = c.WidthMm / 1000f; bool aside = Rules.OldWreck.Lengthwise(c.Name); var parts = look.RootElement.GetProperty("parts");
        Hulk Piece(int i, int way) { var p = parts[i]; return new(new Vector2(p[0].GetInt64(), p[1].GetInt64()) / 1000, p[2].GetInt32() / 1000f, aside ? length : length / 2 - way * at, aside ? width / 2 - way * at : width, aside ? 0 : -way); }
        return new[] { Piece(0, 1), Piece(1, -1) }; // as the rules have them (m7-space-battle §33.2): the bow or the starboard hull first
    })];

    /// <summary>How many old wrecks lie there, as one says it; nothing when there are none. battles: how many battles left them.</summary>
    public static string Lying(int wrecks, int battles = 1) => wrecks == 0 ? "" : $"{Ui.NumberWord(wrecks, true)} {(wrecks == 1 ? "wreck" : "wrecks")} of {(battles > 1 ? "earlier battles" : "an earlier battle")} {(wrecks == 1 ? "lies" : "lie")} here.";

    /// <summary>Puts them on the heights of a chart; k: how many points a metre is. What is a deck, and where a rib shows in it.</summary>
    static byte[] Lay(float[] high, int w, int h, Vector2 mid, float k, Hulk[] hulks)
    {
        var built = new byte[w * h]; foreach (var u in hulks)
        {
            var c = mid + new Vector2(u.At.X, -u.At.Y) * k; float turn = Mathf.DegToRad(u.Nose), half = Math.Max(1.5f, u.Width / 2 * k), end = Math.Max(2, u.Length / 2 * k), far = half + end + 1; var bow = new Vector2(MathF.Sin(turn), -MathF.Cos(turn)); var side = new Vector2(-bow.Y, bow.X);
            for (int y = Math.Max(0, (int)(c.Y - far)); y <= Math.Min(h - 1, (int)(c.Y + far)); y++) for (int x = Math.Max(0, (int)(c.X - far)); x <= Math.Min(w - 1, (int)(c.X + far)); x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) - c; float along = p.Dot(bow), across = p.Dot(side); if (Math.Abs(across) > half || Math.Abs(along) > end) continue;
                float left = end - along * u.Torn; if (u.Torn != 0 && left < Some((int)MathF.Floor(across / 1.6f) + 50, (int)u.Length) * Math.Min(half, end * 0.6f)) continue; // the torn end: strips of different length
                int i = y * w + x; float up = half * Rise * Math.Min(1, (half - Math.Abs(across)) / (half * 0.45f)) + 1; if (up <= high[i]) continue; high[i] = up; built[i] = Mathf.PosMod((int)MathF.Floor(end - along), 4) == 3 ? Rib : Deck;
            }
        }
        return built;
    }

    /// <summary>A small one beside its line, so that everybody knows it on the chart.</summary>
    public static Sheet Sign()
    {
        const int Wide = 36, High = 16; var sheet = new Sheet(Wide, High); var high = new float[Wide * High]; var built = Lay(high, Wide, High, new Vector2(Wide / 2f, High / 2f), 1, [new(new(9.5f, 0.5f), 78, 13, 10, -1), new(new(-8, -0.5f), 100, 16, 10, 1)]);
        Light(sheet, high, built, high.Max(), Burnt, new Color("07080d")); return sheet;
    }
}
