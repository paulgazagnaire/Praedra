using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// For our own check (`-- --space-still x turns=ID`, no picture, and godot/check-places.sh asks it for every place): is every stone, every old wreck, every cloud and every ship of the rules where the player sees it, however the place is turned for its system?
/// A battle is begun as the game begins one, for each of the four turns, with small ships and with an Edict in the wide field. What is drawn is then looked at with the eyes of the player, who stands at the lower edge: to his right has to be the rules' east,
/// up the picture their north. rule: 78-the-campaign-fights §The rules 11
/// </summary>
public static class SpaceTurnCheck
{
    const float Off = 1.5f; // metres that a drawn stone may lie farther from its circles than in the place as it was made
    const float Most = 250; // and so far it may lie there: circles are laid within 110 m, and the tip of a splinter thinner than 40 m has none (SpaceGroundFile.Fit): the longest is one of the Graveyard's
    const float Wider = 25; // metres that it may lie farther off in the wide field, beside what the thing has grown: rules and drawing find the middle of a thing each in their own way

    const float Changed = 0.08f, Beyond = 100; // the outline of a body as drawn now against its circles in the ground file: so much of the area may differ, and no part may lie so many metres outside (the Admiral, 2026-12-26: the drawn hull is the hull the rules know)

    static readonly string[] Old = ["Ark:-250:-150:40:200", "Mandate:200:-300:110:350", "Decree II:300:150:250:160", "Nest:-300:250:320:300", "Grudge:0:0:75:250", "Barricade:50:350:15:300"]; // what an earlier battle left, those that find room

    public static bool All(string id)
    {
        string data = System.IO.Path.Combine(ProjectSettings.GlobalizePath("user://gamedata"), "data"), design = System.IO.Path.Combine(data, "design"); var rules = Rules.SpaceData.Load(data); var screen = SpaceScreen.Load(design); bool good = true;
        float normal = 0; foreach (bool wide in new[] { false, true })
        {
            float as_made = 0; foreach (int turn in new[] { 0, 90, 180, 270 })
            {
                ImmutableArray<Rules.SpaceFleet> fleets = [wide ? Rules.SpaceFleet.Of("Edict", "Writ") : Rules.SpaceFleet.Of("Mandate", "Writ"), Rules.SpaceFleet.Of("Rake", "Wasp")];
                var scene = Rules.SpaceScene.Of(Rules.SpaceGround.Load(design, id).Turned(turn, false) with { Wrecks = [.. Old.Select(Rules.OldWreck.Parse)] }, fleets[0], fleets[1], -1, 1, rules); var battle = Rules.SpaceBattle.Create(scene, rules, 1); var log = SpaceLog.Start(scene, rules, battle.View(0), screen); var place = SpacePlace.Of(log);
                // the player's camera is turned with the place: from the scene to (right, down) as he sees it
                var eye = new Basis(Vector3.Up, Mathf.DegToRad(turn)).Transposed(); Vector2 Seen(Vector3 p) { var q = eye * p; return new Vector2(q.X, q.Z); } Vector2 Told(long x, long y) => new(x / 1000f, -y / 1000f);
                var lines = Drawn(place).Select(b => SpaceGroundFile.Cuts(b.V.Select(v => { var q = Seen(v); return new Vector3(q.X, v.Y, q.Y); }).ToArray(), b.Ix)).Where(c => c.Count > 0 && Width(c) >= 40 * (wide ? SpaceMap.WideSizes : 1)).ToList();
                var stones = scene.Rocks.Where(r => r.Size != "wreck").ToArray(); var rounds = stones.SelectMany(r => r.Circles).Select(c => (At: Told(c.X, c.Y), R: c.R / 1000f)).ToArray(); float stone = 0, round = 0; Vector2 worst = default;
                foreach (var (a, b) in lines.SelectMany(c => c)) if (rounds.Min(c => a.DistanceTo(c.At) - c.R) is var out_ && out_ > stone) { stone = out_; worst = a; } // everything solid lies in a circle
                foreach (var (at, r) in rounds) round = Math.Max(round, lines.Min(c => Inside(at, c) ? 0 : c.Min(l => at.DistanceTo(Geometry2D.GetClosestPointToSegment(at, l.A, l.B)) - r))); // and every circle has something solid in it
                float cloud = Clouds(place.Clouds.Where(c => !c.Beyond).Select(c => c.Rounds.Select(q => (Seen(new Vector3(q.X, 0, q.Z)), q.R)).ToArray()).ToArray(), scene.Gas.Select(g => g.Circles.Select(c => (Told(c.X, c.Y), c.R / 1000f)).ToArray()).ToArray());
                // both halves of an old wreck: where the rules have them, and 100 m further along their noses
                float wreck = 0; var halves = place.Wrecks.SelectMany(w => new[] { w.One, w.Other }).ToArray(); int half = 0;
                foreach (var r in scene.Rocks.Where(r => r.Size == "wreck"))
                {
                    using var look = System.Text.Json.JsonDocument.Parse(r.Look); foreach (var p in look.RootElement.GetProperty("parts").EnumerateArray())
                    {
                        var (at, nose) = halves[half++]; var told = Told(p[0].GetInt64(), p[1].GetInt64()); float bow = Mathf.DegToRad(p[2].GetInt32() / 1000f), drawn = Mathf.DegToRad(nose);
                        wreck = Math.Max(wreck, Math.Max(Seen(at).DistanceTo(told), Seen(at + new Vector3(MathF.Sin(drawn), 0, -MathF.Cos(drawn)) * 100).DistanceTo(told + new Vector2(MathF.Sin(bow), -MathF.Cos(bow)) * 100)));
                    }
                }
                float ship = 0; for (int i = 0; i < scene.Ships.Length; i++) if (battle.View(scene.Ships.Length > 0 && rules[scene.Ships[i].Class].Side == 0 ? 0 : 1).Ship(i) is { } s)
                {
                    float nose = Mathf.DegToRad(SpaceLog.Nose(s.Motion.H)), bow = Mathf.DegToRad(s.Motion.H / 1e6f); var at = SpaceLog.Place(s.Motion.Xmm, s.Motion.Ymm); ship = Math.Max(ship, Seen(at).DistanceTo(Told(s.Motion.Xmm, s.Motion.Ymm))); // a ship and the place 100 m before its bow
                    ship = Math.Max(ship, Seen(at + new Vector3(MathF.Sin(nose), 0, -MathF.Cos(nose)) * 100).DistanceTo(Told(s.Motion.Xmm, s.Motion.Ymm) + new Vector2(MathF.Sin(bow), -MathF.Cos(bow)) * 100)); var (x, y) = SpaceLog.Mm(at); ship = Math.Max(ship, Math.Max(Math.Abs(x - s.Motion.Xmm), Math.Abs(y - s.Motion.Ymm)) / 1000f);
                }
                float off = Math.Max(stone, round); if (turn == 0) { as_made = off; if (!wide) normal = off; } bool right = off <= as_made + Off && off <= (wide ? normal * SpaceMap.WideSizes + Wider : Most) && cloud < 6 && wreck < 2 && half == halves.Length && ship < 2 && place.Lies == turn; good &= right;
                GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(right ? "ok  " : "no  ")} {id} turned {turn}{(wide ? ", wide" : "")}: {lines.Count} stones as drawn and {rounds.Length} circles of the rules at most {off:0.0} m apart (as he sees it {worst.X:0} m to the right, {-worst.Y:0} m up), {place.Clouds.Count} clouds {cloud:0.0} m, {place.Wrecks.Count} old wrecks {wreck:0.00} m, {scene.Ships.Length} ships {ship:0.00} m"));
            }
        }
        // and whoever changed a shape has not changed a wall: the outline as drawn against the outline in the file
        foreach (var (what, outside, farthest, empty) in SpaceGroundFile.Compare(SpaceMap.Of(id), design))
        {
            bool right = outside <= Changed && farthest <= Beyond && empty <= Changed; good &= right; if (!right || outside + empty > 0.005f) GD.Print(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{(right ? "ok  " : "no  ")} {id}, {what}: {outside * 100:0.0} of 100 of its outline is drawn outside of the ground file's circles, at most {farthest:0} m; {empty * 100:0.0} of 100 of those has nothing drawn in it"));
        }
        return good;
    }

    /// <summary>Everything solid as the picture gets it, in metres.</summary>
    internal static IEnumerable<(Vector3[] V, int[] Ix)> Drawn(SpacePlace place)
    {
        foreach (var b in place.Bodies) { var at = b.Place; yield return (b.Form.V.Select(v => at * v).ToArray(), b.Form.Ix); }
        foreach (var r in place.Rocks) { var at = SpaceRocks.Place(r); var mesh = SpaceRocks.Mesh(r).SurfaceGetArrays(0); var ix = (int[])mesh[(int)Mesh.ArrayType.Index]; var v = ((Vector3[])mesh[(int)Mesh.ArrayType.Vertex]).Select(q => at * q).ToArray(); yield return (v, ix is { Length: > 0 } ? ix : Enumerable.Range(0, v.Length).ToArray()); }
    }
    static float Width(List<(Vector2 A, Vector2 B)> cuts) => Math.Max(cuts.Max(c => c.A.X) - cuts.Min(c => c.A.X), cuts.Max(c => c.A.Y) - cuts.Min(c => c.A.Y));
    static bool Inside(Vector2 p, List<(Vector2 A, Vector2 B)> cuts) { int round = 0; foreach (var (a, b) in cuts) if (a.Y > p.Y != b.Y > p.Y && a.X + (p.Y - a.Y) / (b.Y - a.Y) * (b.X - a.X) > p.X) round += b.Y > a.Y ? 1 : -1; return round != 0; }
    /// <summary>How far the worst circle of a cloud as drawn lies from its own circle in the rules; the clouds stand in the same order.</summary>
    static float Clouds((Vector2 At, float R)[][] drawn, (Vector2 At, float R)[][] told) => drawn.Length != told.Length ? float.PositiveInfinity : drawn.Zip(told).SelectMany(p => p.Second.Select(t => p.First.Min(d => d.At.DistanceTo(t.At) + Math.Abs(d.R - t.R)))).DefaultIfEmpty().Max();
}
