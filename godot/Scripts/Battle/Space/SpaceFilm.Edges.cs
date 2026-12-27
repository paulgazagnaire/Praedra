using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>The white line round a chosen ship fits its hull, also from close by (QA-251): every hull there is, seen from eight sides, from near and from far, against all its faces laid on the field. Then two pictures from the battle.</summary>
public partial class SpaceFilm
{
    IEnumerable<int> Edges()
    {
        if (Opt("part", "") == "card") { foreach (int i in Fourteen()) yield return i; yield break; }
        double worst = 0, sum = 0; int asked = 0, wide = 0, runs = 0; string where = ""; ulong took = 0; int times1 = 0; int through = 0; double deep = 0; string cut = ""; const float Deep = 0.6f; /* of 100 of its length that a hull may stand out over its line: at the nearest view about as much as the line is wide */
        foreach (string cls in SpaceShips.All)
        {
            var k = SpaceShips.Get(cls); if (k.Fighter) continue; float bad = 0; int before = wide;
            foreach (float times in new[] { 1.1f, 2.5f, 12f }) for (int turn = 0; turn < 8; turn++)
            {
                float way = turn * Mathf.Tau / 8 + 0.2f, down = 52 * Mathf.Pi / 180, far = Math.Max(k.Length, 260) * times; var camera = new Vector3(MathF.Cos(way) * MathF.Cos(down), MathF.Sin(down), MathF.Sin(way) * MathF.Cos(down)) * far;
                ulong from1 = Time.GetTicksUsec(); for (int n = 0; n < 20; n++) SpaceOutline.Of(k, Transform3D.Identity, camera, 0, true); took += Time.GetTicksUsec() - from1; times1 += 20; var line = SpaceOutline.Of(k, Transform3D.Identity, camera, k.Length * 0.004f, true); /* as wide as it is drawn, so that a thin stern does not count as a crossing */ Vector2 Laid(Vector3 p) { p = camera + (p - camera) * (camera.Y / Math.Max(1, camera.Y - p.Y)); return new(-p.Z, p.X); } // the bow points to -Z
                var skin = new Vector2[k.Skin.Length]; float front = float.MinValue, back = float.MaxValue; for (int i = 0; i < skin.Length; i++) { skin[i] = Laid(k.Skin[i]); front = Math.Max(front, skin[i].X); back = Math.Min(back, skin[i].X); }
                const int At = 240; /* 60 places stepped over the corners of the drums too */ var hull = new (float Least, float Most)[At]; Array.Fill(hull, (float.MaxValue, float.MinValue)); float step = (front - back) / At;
                void Put(Vector2 a, Vector2 b) { if (a.X > b.X) (a, b) = (b, a); int from = Math.Max(0, (int)MathF.Ceiling((a.X - back) / step - 0.5f)), to = Math.Min(At - 1, (int)MathF.Floor((b.X - back) / step - 0.5f)); for (int n = from; n <= to; n++) { float x = b.X - a.X < 1e-4f ? a.Y : a.Y + (back + (n + 0.5f) * step - a.X) / (b.X - a.X) * (b.Y - a.Y); hull[n] = (Math.Min(hull[n].Least, x), Math.Max(hull[n].Most, x)); } }
                for (int t = 0; t < skin.Length; t += 3) for (int e = 0; e < 3; e++) Put(skin[t + e], skin[t + (e + 1) % 3]); var drawn = line.Select(p => new Vector2(-p.Z, p.X)).ToArray();
                for (int n = 0; n < At; n++) if (hull[n].Most > hull[n].Least) foreach (float y in new[] { hull[n].Least, hull[n].Most }) { var at = new Vector2(back + (n + 0.5f) * step, y); float off = float.MaxValue; for (int i = 0; i < drawn.Length; i++) off = Math.Min(off, at.DistanceTo(Geometry2D.GetClosestPointToSegment(at, drawn[i], drawn[(i + 1) % drawn.Length]))); float share = off / k.Length * 100; asked++; sum += share; if (off > 0 && !Geometry2D.IsPointInPolygon(at, drawn)) { if (share > Deep) through++; if (share > deep) { deep = share; cut = $"{cls} from {times} of its length, side {turn}"; } } bad = Math.Max(bad, share); if (share > 4) wide++; if (share > worst) { worst = share; where = $"{cls} from {times} of its length, side {turn}"; } }
                for (int i = 0; i < line.Length; i++) for (int j = i + 2; j < line.Length; j++) if ((i != 0 || j != line.Length - 1) && Geometry2D.SegmentIntersectsSegment(new(line[i].X, line[i].Z), new(line[i + 1].X, line[i + 1].Z), new(line[j].X, line[j].Z), new(line[(j + 1) % line.Length].X, line[(j + 1) % line.Length].Z)).VariantType != Variant.Type.Nil) { runs++; i = line.Length; break; }
            }
            GD.Print($"     {cls}: at most {bad:0.0} of 100 of its length off, {wide - before} places more than 4"); yield return 0;
        }
        Check("the line lies on the hull", wide * 200 < asked, $"{wide} of {asked} places are more than 4 of 100 of the ship's length off, {sum / asked:0.00} in the middle, worst {worst:0.0} ({where})"); Check("nothing of the hull stands out over the line", through * 100 < asked, $"{through} of {asked} places more than {Deep} of 100 of its length, at most {deep:0.0} ({cut})"); GD.Print($"     one line takes {took / (double)times1:0} microseconds"); GD.Print($"     outside the line: {through} of {asked} places, at most {deep:0.00} of 100 ({cut})"); Check("the line never crosses itself", runs == 0, $"{runs} lines"); GD.Print($"     {wide} of {asked} places more than 4 of 100 off, {sum / asked:0.00} in the middle, worst {worst:0.0} ({where}); {runs} lines cross themselves");
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "edges", Opens = false, StopsAtContact = false, ByHand = Dt, Seed = 1, Choice = new SpaceChoice { Place = "belt", Side = 1, Fleets = [Rules.SpaceFleet.Of("Writ"), Rules.SpaceFleet.Of("Ark", "Nest")] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (!_c.Paused) Hit(Key.Space); yield return 0; foreach (string cls in new[] { "Ark", "Nest" }) { int ship = _c.Log.Ships.First(s => s.Class == cls).Id; foreach (int i in Choose(ship)) yield return i; Over(_c.Scene.Ships[ship].Node.Position, cls == "Ark" ? 1700 : 1100, 0.6f); yield return 0; yield return 0; foreach (int i in Keep($"edges-{cls}")) yield return i; }
    }

    /// <summary>The end card with fourteen ships on one side, as after What the Hand Left, in two minutes and not in six: --space-trial edges part=card. The picture is taken when the card stands, not six seconds after the last shot: the one of the bombs trial showed a burning wreck and no card.</summary>
    IEnumerable<int> Fourteen()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = "edges", Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Seed = 1, Choice = new SpaceChoice { Place = "belt", Fleets = [Rules.SpaceFleet.Of("Writ", "Writ", "Injunction"), Rules.SpaceFleet.Of("Barricade", "Ark", "Ark", "Ark", "Ark", "Shiv", "Shiv", "Grudge", "Grudge", "Rake", "Rake", "Rake", "Wasp", "Wasp")] } }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; while (View.Result == null && _c.Clock < 900) { if (_c.Paused) Hit(Key.Space); yield return 0; }
        GD.Print($"     end at {_c.Clock:0} s: {View.Result?.Reason}"); foreach (int i in Wait(20)) yield return i; foreach (int i in Keep("card")) yield return i; Rect2[] names = [.. _c.Card?.NamesDrawn ?? []], pictures = [.. _c.Card?.PicturesDrawn ?? []];
        Check("no name on the card runs into another", names.Length > 14 && !names.Where((n, k) => names.Skip(k + 1).Any(m => n.Intersects(m))).Any(), $"{names.Length} names"); Check("no ship's picture on the card touches another", pictures.Length > 14 && !pictures.Where((n, k) => pictures.Skip(k + 1).Any(m => n.Grow(1).Intersects(m))).Any(), $"{pictures.Length} pictures: {string.Join(", ", pictures.Select(n => $"{n.Position.X:0}+{n.Size.X:0}"))}"); GD.Print($"     {pictures.Length} pictures: {string.Join(", ", pictures.Select(n => $"{n.Position.X:0}+{n.Size.X:0}"))}");
    }
}
