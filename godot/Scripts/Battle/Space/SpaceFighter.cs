using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>One fighter stands for a whole squadron (62-work-order-one-fighter, after Paul: "i think fighters are way too numerous"). What makes it easy to find and to tell apart: its size, its flame, and the trail in the colour of its side.</summary>
public static class SpaceFighter
{
    const float Lasts = 1.2f; const int Pieces = 12; // seconds of its own path behind it; straight pieces the trail is drawn in
    /// <summary>Metres it is drawn long. At its true length nobody would find it, at six times that it was lost between the small rocks; every fighter stays well under the smallest ship.</summary>
    public static float Drawn(float life) => 90 + 3 * life;

    /// <summary>The flame, and the trail along the way it really flew. path: its place at any moment; the trail never looks further back than since (its launch). metre: metres in a pixel of a picture 1,080 high; from far away the trail stays as wide as a thin line needs to be seen.</summary>
    public static void Behind(SpaceFx fx, Func<float, Vector3> path, float t, float drawn, bool you, float seed, float metre, float since = float.NegativeInfinity)
    {
        var at = path(t); var back = (path(t - 0.05f) - at).Normalized(); var stern = at + back * drawn * 0.42f; fx.Flame(stern, stern + back * drawn * 0.9f, drawn * 0.085f, SpaceLook.Engine * 1.5f, seed); fx.Glow(stern, drawn * 0.17f, SpaceLook.Engine, 1, 0);
        // every point of the trail is where the stern was at that moment: it bends where the fighter bent
        var ink = (you ? SpaceLook.You : SpaceLook.Foe) * 2.1f; float wide = Math.Max(drawn / 20, 2.2f * metre), thin = 0.5f * metre, from = Math.Max(t - Lasts, since), step = (t - from) / Pieces; var head = stern; if (step <= 0) return;
        for (int i = 1; i <= Pieces; i++)
        {
            float then = t - i * step, left = 1 - i / (float)Pieces, was = 1 - (i - 1) / (float)Pieces; var here = path(then); var tail = here + (path(then - 0.05f) - here).Normalized() * drawn * 0.42f; fx.Streak(tail, head, wide * left * 0.5f + thin, wide * was * 0.5f + thin, ink, MathF.Pow((left + was) / 2, 0.7f)); head = tail;
        }
    }
}
