using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Lower right: the chosen ship itself (70-the-battle-screen, B5). It lies there from above, bow to the right, as its model is, with every turret at its place; round it its four sides, each with how far its guns are loaded and whether they have a target.
// The pointer on a side shows on the field how far that side reaches; a click turns it to the enemy. Several ships chosen: all of them, small, side by side.
public partial class SpaceCommand
{
    const float ShipWide = 344, ShipHigh = 344, Rx = 146, Ry = 72, Inner = 9; const int PlanLong = 205, PlanWide = 92, SmallLong = 72, SmallWide = 34; // points: the pane, the outer ring, from ring to ring; the ship on it
    Rules.GunArc? _side; readonly Dictionary<(int Ship, string Mount), float> _firedAt = new(); const float Flash = 0.45f; // the side under the pointer; when a turret fired last; seconds it stays bright
    static readonly Rules.GunArc[] Sides = [Rules.GunArc.Bow, Rules.GunArc.Starboard, Rules.GunArc.Stern, Rules.GunArc.Port];
    static (float From, float To) Around(Rules.GunArc arc) => arc switch { Rules.GunArc.Bow => (-26, 26), Rules.GunArc.Starboard => (40, 140), Rules.GunArc.Stern => (154, 206), _ => (220, 320) };
    /// <summary>The pictures of these classes from above, worked out while the battle is made ready.</summary>
    static void Plans(IEnumerable<string> classes) { foreach (string c in classes.Distinct()) { SpaceIcons.From(SpaceShips.Get(c), PlanLong, PlanWide); SpaceIcons.From(SpaceShips.Get(c), SmallLong, SmallWide); } }

    void WriteShip(SpacePane p)
    {
        var size = Wide; float x0 = size.X - ShipWide, high = size.Y; var ships = _chosen.Select(i => _view.Ship(i)).Where(s => s != null).ToArray(); p.Box = new Rect2(x0, high - ShipHigh, ShipWide, ShipHigh); p.Dark = new Rect2(x0 + 34, high - 292, ShipWide, 308); p.Fades = new Vector4(90, 80, 0, 0);
        if (ships.Length > 1) { Several(p, ships, x0, high); return; } var s = ships[0]; var c = s.Class; var mid = new Vector2(size.X - 178, high - 162); int Of(Rules.SpaceSystem w) => Math.Min(4, s.Systems[(int)w]); int gunsOut = Of(Rules.SpaceSystem.Weapons), enginesOut = (s.State & 4) != 0 ? 4 : Of(Rules.SpaceSystem.Engines);
        p.Words(x0, high - 338, Which(s.Id), Bright, 32); var icon = SpaceIcons.Class(c.Name, "you"); p.Picture(size.X - 20 - icon.GetWidth(), high - 332, icon); float line = high - 302; foreach (string words in Broken(OwnLine(s.Id), ShipWide - 20)) { p.Words(x0, line, words, Look.Muted); line += High1; } // the enemy had one, his own had none (order 223)
        // the ship, and what flames at its stern
        var kind = SpaceShips.Get(c.Name); var plan = SpaceIcons.From(kind, PlanLong, PlanWide); p.Picture(mid.X - plan.Of.GetWidth() / 2f, mid.Y - plan.Of.GetHeight() / 2f, plan.Of);
        var engines = kind.Engines.Select(e => MathF.Round(mid.Y + e.X * plan.Scale)).Distinct().Order().ToList(); for (int i = engines.Count - 1; i > 0; i--) if (engines[i] - engines[i - 1] < 6) engines.RemoveAt(i); int dead = (int)MathF.Ceiling(engines.Count * enginesOut / 4f); float stern = mid.X - plan.Of.GetWidth() / 2f; bool burns = s.Thrust.Main != 0;
        for (int i = 0; i < engines.Count; i++) { bool gone = i >= engines.Count - dead; p.Fill(stern - 7, engines[i] - 2, 6, 5, gone ? enginesOut == 4 ? Red : Amber : burns ? Pulse1 : Ui.You); if (burns && !gone) p.Fill(stern - 14, engines[i] - 1, 6, 3, new Color(Ui.You, 0.6f)); }
        // every turret: bright in the moment it fires, a barrel beside it; grey while it loads; red when it is shot out
        var lost = new HashSet<int>(); foreach (var b in c.Batteries) { var mounts = b.Mounts.Distinct().ToArray(); for (int i = mounts.Length - mounts.Length * gunsOut / 4; i < mounts.Length; i++) lost.Add(mounts[i]); }
        for (int i = 0; i < c.Turrets.Length; i++)
        {
            var t = c.Turrets[i]; var gun = c.Batteries.FirstOrDefault(b => b.Mounts.Contains(i)); if (gun == null) continue; bool fires = !lost.Contains(i) && _clock - _firedAt.GetValueOrDefault((s.Id, t.Id), -9) < Flash; float big = gun.Gun == Rules.GunKind.Heavy ? 6 : gun.Gun == Rules.GunKind.Pulse ? 4 : 3; var at = (mid + new Vector2(t.AlongMm, t.AcrossMm) * (plan.Scale / 1000) - Vector2.One * big / 2).Round();
            p.Fill(at.X - 1, at.Y - 1, big + 2, big + 2, Look.Band); p.Fill(at.X, at.Y, big, big, lost.Contains(i) ? Red : fires ? Colors.White : Look.Muted); if (!fires || big < 4) continue;
            var (dx, dy) = gun.Arc switch { Rules.GunArc.Bow => (1, 0), Rules.GunArc.Stern => (-1, 0), Rules.GunArc.Port => (0, -1), _ => (0, 1) }; for (int k = -1; k <= 1; k += 2) { float bx = at.X + big / 2 - 0.5f, by = at.Y + big / 2 - 0.5f; if (dx != 0) p.Fill(dx > 0 ? at.X + big : at.X - 7, by + k, 7, 1, Colors.White); else p.Fill(bx + k, dy > 0 ? at.Y + big : at.Y - 7, 1, 7, Colors.White); }
        }
        // its four sides
        var loads = Reloads(s); foreach (var arc in Sides)
        {
            var (from, to) = Around(arc); int ring = 0; bool hot = _side == arc, any = false; string number = null; bool aims = false; for (int i = 0; i < c.Batteries.Length; i++)
            {
                var b = c.Batteries[i]; if (b.Arc != arc) continue; var (_, gun, left, ready, target) = loads[i]; var r = new Vector2(Rx - ring * Inner, Ry - ring * Inner); float wide = ring == 0 ? 2.5f : 1, whole = to - from; bool dots = gun == Rules.GunKind.Ciws; ring++; any = true; if (number == null) (number, aims) = (s.Guns[i].ShellsLeft.ToString(), target);
                var ink = gun == Rules.GunKind.Heavy || dots ? target ? Ui.You : Look.Muted : target ? Pulse1 : Look.Muted; if (left <= 0) ink = Red; float reach = left * whole;
                if (dots) { p.Arc(mid, r, from, to, ring == 1 ? 6 : 5, Look.Line, true); p.Arc(mid, r, from, from + reach * ready, ring == 1 ? 6 : 5, ink, true); if (left < 1) p.Arc(mid, r, from + reach, to, 6, new Color(Red, 0.7f), true); }
                else { p.Arc(mid, r, from, to, wide, hot && ring == 1 ? Line1 : Look.Line); if (left < 1) p.Arc(mid, r, from + reach, to, wide, new Color(Red, 0.45f)); p.Arc(mid, r, from, from + reach * ready, wide, hot && !target ? Look.Text : ink); }
            }
            if (!any) { p.Arc(mid, new Vector2(Rx, Ry), from, to, 0.5f, Look.Line); number = "0"; }
            var (nx, ny) = arc switch { Rules.GunArc.Bow => (mid.X + 162, mid.Y - 10), Rules.GunArc.Stern => (mid.X - 162, mid.Y - 10), Rules.GunArc.Port => (mid.X, mid.Y - Ry - 22), _ => (mid.X, mid.Y + Ry + 3) }; p.Words(nx, ny, number, !any ? Look.Dim : hot ? Bright : aims ? Ui.You : Look.Soft, middle: true);
            p.Spots.Add(new(arc switch { Rules.GunArc.Bow => new Rect2(mid.X + 116, mid.Y - 44, 62, 88), Rules.GunArc.Stern => new Rect2(mid.X - 178, mid.Y - 44, 62, 88), Rules.GunArc.Port => new Rect2(mid.X - 112, mid.Y - Ry - 22, 224, 42), _ => new Rect2(mid.X - 112, mid.Y + Ry - 20, 224, 42) }, "side", (int)arc));
        }
        // hull and shield in numbers, and how many hits its engines and guns have taken of the four they can take
        float y = high - 64; bool hurt = s.Hull < c.HullMilli * Weak1; p.Words(x0, y, "Hull", Look.Muted); p.Bar(x0 + 48, y + 8, 88, 4, s.Hull / (float)c.HullMilli, hurt ? Red : Look.Text); p.Words(x0 + 146, y, (s.Hull / 1000).ToString(), hurt ? Red : Look.Text);
        bool gen = s.Systems[(int)Rules.SpaceSystem.ShieldGen] > 0; string shield = SpaceCold.Card(_view, s) != "" && s.Shield == 0 ? "cold" : s.Shield > 0 ? (s.Shield / 1000).ToString() : c.ShieldMilli == 0 ? "none" : s.ShieldBackAt < 0 ? "gone" : ShieldWords(s) is var w && w.StartsWith("Shield back in ", StringComparison.Ordinal) ? w[15..] : "down"; p.Words(x0, y + 20, "Shield", s.ShieldBackAt < 0 && s.Shield == 0 && c.ShieldMilli > 0 && s.WarmAt == 0 ? Red : gen ? Amber : Look.Muted); p.Bar(x0 + 48, y + 28, 88, 4, c.ShieldMilli == 0 ? 0 : s.Shield / (float)c.ShieldMilli, Ui.You); p.Words(x0 + 146, y + 20, shield, s.Shield > 0 ? Look.Text : Amber);
        Marks(y, "Engines", enginesOut); if (!c.Batteries.IsDefaultOrEmpty) Marks(y + 20, "Guns", gunsOut);
        void Marks(float at, string word, int hits) { p.Words(size.X - 126, at, word, hits == 4 ? Red : Look.Muted); for (int i = 0; i < 4; i++) p.Fill(size.X - 62 + i * 12, at + 6, 8, 8, i >= 4 - hits ? hits == 4 ? Red : Amber : Look.Soft); }
    }

    /// <summary>What a ship of his is good at and where it is weak: the line that an enemy of its class has in the upper right.</summary>
    public string OwnLine(int ship) => _screen.OwnWords.GetValueOrDefault(_log.Ships[ship].Class, "");

    /// <summary>All that are chosen, four in a row, each with its hull and its shield; a click picks one of them.</summary>
    void Several(SpacePane p, Rules.ShipView[] ships, float x0, float high)
    {
        const float CellWide = 84, CellHigh = 62; int rows = (ships.Length + 3) / 4; float top = high - 26 - rows * CellHigh, y0 = top - 44; p.Box = new Rect2(x0, y0, ShipWide, high - y0); p.Dark = new Rect2(x0 + 34, y0 + 40, ShipWide, high - y0); p.Words(x0, y0, $"{ships.Length} ships", Bright, 32); if (_loose.Count > 0) p.Words(x0 + SpacePane.Wide($"{ships.Length} ships", 32) + 12, y0 + 14, $"and {_loose.Count} squadron{(_loose.Count == 1 ? "" : "s")}", Look.Soft);
        for (int i = 0; i < ships.Length; i++)
        {
            var s = ships[i]; var box = new Rect2(x0 + i % 4 * CellWide, top + i / 4 * CellHigh, CellWide - 6, CellHigh - 6); bool hot = _overPanel && box.HasPoint(Pointer), hurt = s.Hull < s.Class.HullMilli * Weak1; if (hot) p.Fill(box.Position.X, box.Position.Y, box.Size.X, box.Size.Y, Look.Line);
            var plan = SpaceIcons.From(SpaceShips.Get(s.Class.Name), SmallLong, SmallWide); p.Picture(box.GetCenter().X - plan.Of.GetWidth() / 2f, box.Position.Y + 20 - plan.Of.GetHeight() / 2f, plan.Of, 1, hot ? 1 : 0.85f); p.Bar(box.Position.X + 4, box.End.Y - 14, box.Size.X - 8, 4, s.Hull / (float)s.Class.HullMilli, hurt ? Red : Look.Text); if (s.Class.ShieldMilli > 0) p.Bar(box.Position.X + 4, box.End.Y - 8, box.Size.X - 8, 3, s.Shield / (float)s.Class.ShieldMilli, Ui.You); p.Spots.Add(new(box, "ship", s.Id));
        }
    }

    // ---------------------------------------------------------------- one side

    /// <summary>"10 heavy shells every 20 s, 3.3 km.": what this side fires, and what a click does.</summary>
    string SideWords(Rules.GunArc arc)
    {
        var s = _view.Ship(_chosen[0]); string where = arc switch { Rules.GunArc.Bow => "Ahead.", Rules.GunArc.Stern => "Astern.", Rules.GunArc.Port => "To port.", _ => "To starboard." }; var guns = s.Class.Batteries.Select((b, i) => (b, Left: s.Guns[i].ShellsLeft)).Where(q => q.b.Arc == arc).ToArray(); if (guns.Length == 0) return where + " No guns on this side.";
        var parts = guns.Select((q, i) => { string km = (q.b.ReachMm / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " km"; return q.b.Gun switch { Rules.GunKind.Heavy => $"{q.Left} heavy shells every {q.b.ReloadTicks / 10} s, {km}", Rules.GunKind.Pulse => $"{q.Left} pulse every {q.b.ReloadTicks / 10} s, {km}", _ => $"{q.Left} CIWS, {km}" }; });
        return $"{where} {string.Join("; ", parts)}." + (TurnsTo() is >= 0 and int foe ? $" Click: turn it to the {_log.Ships[foe].Class}." : "");
    }
    /// <summary>Whom a side is turned to: the ship it attacks, else the nearest enemy in sight.</summary>
    int TurnsTo()
    {
        int me = _chosen[0]; if (OrderOf(me) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null) return o.Target; var at = Place(_view.Ship(me).Motion); return _view.Ships.Where(s => s.Side != Side).OrderBy(s => Place(s.Motion).DistanceTo(at)).ThenBy(s => s.Id).Select(s => s.Id).DefaultIfEmpty(-1).First();
    }
    void TurnSide(Rules.GunArc arc)
    {
        int foe = TurnsTo(); if (foe < 0) { Refuse("No enemy in sight", Pointer); return; } Give([SideTo(_chosen[0], foe, arc)]);
    }
    /// <summary>On the field, while the pointer is on a side: how far each of its guns reaches there.</summary>
    void DrawSide()
    {
        if (_side is not { } arc || _chosen.Count != 1 || _view.Ship(_chosen[0]) is not { } s) return; var me = _s.Ships[s.Id]; var at = Lifted(s.Id); var bow = Ahead(me.Flight.Nose(_clock)); var right = new Vector3(-bow.Z, 0, bow.X); float half = s.Class.LengthMm / 2000f /* reach counts from the hull of the class. rule: m7-space-battle §6.1 (order 217), §12.2 */, mid = arc switch { Rules.GunArc.Bow => 0, Rules.GunArc.Starboard => Mathf.Pi / 2, Rules.GunArc.Stern => Mathf.Pi, _ => -Mathf.Pi / 2 }, far = 0;
        foreach (var b in s.Class.Batteries.Where(b => b.Arc == arc)) { float reach = b.ReachMm / 1000f; far = Math.Max(far, reach); var line = new Vector3[33]; for (int i = 0; i <= 32; i++) line[i] = On(mid + (i / 32f - 0.5f) * Mathf.Pi / 2, reach); _ink.Line(line, Way * 1.3f, b.Gun == Rules.GunKind.Heavy ? 5 : 2.4f); }
        for (int k = -1; k <= 1; k += 2) _ink.Line(On(mid + k * Mathf.Pi / 4, me.Long * 0.3f), On(mid + k * Mathf.Pi / 4, far), Way * 0.5f, 1.4f);
        Vector3 On(float a, float reach) => at + bow * (MathF.Cos(a) * reach + half * Math.Clamp(MathF.Cos(a) * 20, -1, 1)) + right * (MathF.Sin(a) * reach);
    }
}
