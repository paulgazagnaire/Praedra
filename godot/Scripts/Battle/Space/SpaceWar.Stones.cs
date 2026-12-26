using System;
using System.Collections.Generic;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What the heavy shells do that strike no ship (orders 142 and 164).</summary>
public sealed partial class SpaceWar
{
    /// <summary>A heavy shell that ended on something solid that is no ship. At: when. Stone: on what (<see cref="SpaceScars"/>), below 0 if nothing is drawn there. A turn of a gun sends two to five shells at the same spot in the same moment: one of them leads
    /// and throws all the dust, the others (Lead is that one) only a flash and a few chips, else five balls of dust stood in one another and cost five times as much. Others: how many came with it.</summary>
    public sealed class Blow { public float At { get; init; } public int Stone { get; init; } public Vector3 Spot { get; init; } public Blow Lead { get; set; } public int Others { get; set; } }

    /// <summary>The marks that shells have left, in the order they were found; each counts from its own moment on.</summary>
    public readonly List<SpaceScars.Scar> Scars = new();
    /// <summary>Everything solid that a shell can end on in this battle.</summary>
    public SpaceScars Stones => _stones;
    readonly SpaceScars _stones; readonly Dictionary<int, Blow> _blowOf = new(); readonly List<Blow> _blows = new();

    /// <summary>Seconds and metres: so close together shells count as one blow. Seconds that the lumps it broke off can be seen.</summary>
    const float Together = 0.35f, Beside = 160; public const float RockLasts = 21;
    const float ScarWide = 76; // the mark of the smallest heavy gun, its radius in metres

    /// <summary>A shell strikes. The same shell (seed) strikes once, however often its turn is laid out.</summary>
    Blow Strike(float at, int stone, Vector3 spot, Vector3 face, Vector3 way, float size, int seed)
    {
        if (_blowOf.TryGetValue(seed, out var blow)) return blow; blow = new Blow { At = at, Stone = stone, Spot = spot, Lead = _blows.Find(b => b.Lead == null && b.Stone == stone && MathF.Abs(b.At - at) < Together && b.Spot.DistanceTo(spot) < Beside) };
        if (blow.Lead != null) blow.Lead.Others++; _blowOf[seed] = blow; _blows.Add(blow); if (stone >= 0) SpaceScars.Add(Scars, at, stone, spot, face, way, Math.Min(_stones.Fits(stone), ScarWide * MathF.Sqrt(size) * (0.75f + 0.5f * H(seed, 7)))); return blow;
    }

    /// <summary>The rules know no height, and the circles they lay round a rock reach a little farther than the rock: some shells would end in the empty air beside it, over it or under it. The rules say when a shell leaves whether a rock will end it, so it is aimed at the
    /// stone that is drawn from the start: at its shoulder if that can be, where one sees from above what it did, else at its flank, else a little to one side. A ship that stands before the rock may still
    /// stop it (there: when the shell passes the place that was aimed at; and whoever else is near its way, Passes): so far its way may not change by more than a few metres.</summary>
    Line Onto(Line line, float there)
    {
        float takes = line.Ends - line.Leaves; if (takes < 0.05f) return line; if (there >= line.Ends) there = line.Leaves; there = Math.Max(there, Passes(line)); var end = line.At(line.Ends); var side = line.Speed.Cross(Vector3.Up).Normalized(); float steep = 40 + 0.12f * end.DistanceTo(line.From), passes = (there - line.Leaves) / takes;
        foreach (float off in Aside) foreach (float high in Heights) if (Hits(high, off)) return Turned(high, off); else if (off > 0 && Hits(high, -off)) return Turned(high, -off);
        return line;
        Vector3 To(float high, float off) => end with { Y = high } + side * off; Line Turned(float high, float off) => line with { Speed = (To(high, off) - line.From) / takes };
        bool Hits(float high, float off)
        {
            var to = To(high, off); if (MathF.Abs(to.Y - line.From.Y) > steep || passes * MathF.Abs(high - end.Y) > 25 || passes * off > 12 || passes * off < -12) return false;
            var way = (to - line.From).Normalized(); return _stones.Meets(to - way * Math.Min(Before, to.DistanceTo(line.From)), way, Before + Behind) != null;
        }
    }
    /// <summary>When a shell has passed the last of those that are near its way and could stop it, if everybody flies on as they do now; nobody: when it leaves.</summary>
    float Passes(Line line)
    {
        const float Near = 300; float last = line.Leaves, fast = Math.Max(1, line.Speed.Length()); var way = line.Speed / fast; for (int i = 0; i < _f.Length; i++)
        {
            float t = line.Leaves, wide = (_ships[i].Length + _ships[i].Width) / 2 + Near; for (int n = 0; n < 3; n++) t = Math.Clamp(line.Leaves + (_f[i].Flat(t) - line.From).Dot(way) / fast, line.Leaves, line.Ends);
            if (Stops(line, i, t) && Flat(_f[i].Flat(t) - line.At(t)) < wide) last = Math.Max(last, Math.Min(line.Ends, t + wide / fast));
        }
        return last;
    }
    static readonly float[] Heights = [150, 110, 70, 35, 0, -40, -90, -150], Aside = [0, 60, 120, 200]; const float Before = 150, Behind = 600; // metres: so far before the end that the rules give a shell the stone may begin, and so far behind it

    /// <summary>A shell that a rock takes ends on the stone that is drawn, where its line meets it, and leaves its mark there. If its line meets none it ends beside the nearest, and what it does is seen on that.</summary>
    (Vector3 At, float Lands, Blow Blow) OnStone(Line line, float lands, int seed, float size)
    {
        float fast = line.Speed.Length(); var way = line.Speed / fast; var end = line.At(lands); var from = end - way * Math.Min(Before, fast * (lands - line.Leaves)); int stone = -1; Vector3 spot = end, face = default;
        if (_stones.Meets(from, way, Before + Behind) is var (far, on, looks)) (stone, spot, face) = (on, from + way * far, looks); else if (_stones.Near(end, 320) is var (near, by, there)) (stone, spot, face) = (by, near, there);
        lands = Math.Max(line.Leaves + (spot - line.From).Dot(way) / fast, line.Leaves + 0.01f); return (line.At(lands), lands, Strike(lands, stone, spot, face, way, size, seed));
    }
}
