using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Leaving the field (67-the-raid, part D). What the player has to feel: I see that they are leaving, I see how long I still have, and I can do something about it. So the seconds stand at the ship itself, and on its mark at the edge when it is outside the picture.
// When a ship is gone the rules say (LeavesAt). Of an enemy they only say it once its jump drive counts; until then the screen measures what the player sees himself: how far it is from the edge on its course, and how fast it flies. rule: m7-space-battle §19
public partial class SpaceCommand
{
    // ---------------------------------------------------------------- the order

    /// <summary>The waypoints the player has set and the ship has not passed; the place at the edge where a retreat ends is not one of them, the rules choose it.</summary>
    ImmutableArray<(long X, long Y)> Set(int ship) { var left = Left(ship); return OrderOf(ship)?.Kind == Rules.SpaceOrderKind.Retreat && !_newest.ContainsKey(ship) && !left.IsEmpty ? left[..^1] : left; }

    /// <summary>What the button orders: the chosen ships that can leave go the soonest way to the edge; after: along the waypoints they already have, and from the last one to the edge.</summary>
    Rules.SpaceOrder[] LeaveOrders(bool after) => _chosen.Where(i => _view.Ship(i) is { CannotLeave: null }).Select(i => Rules.SpaceOrder.Retreat(i, after ? [.. Set(i)] : [])).ToArray();
    void Retreat(bool after)
    {
        if (_chosen.Count == 0 || Over) { Give([]); return; } var orders = LeaveOrders(after); if (orders.Length == 0) { Refuse(Why(_view.Ship(_chosen[0])?.CannotLeave ?? ""), Pointer); return; }
        var lit = orders.Select(o => o.Ship).Where(i => Shines(i) && !Retreats(i)).ToArray(); _backing = _holds = _strikes = false; Give(orders);
        if (lit.Length > 0) Put(lit[0], lit.Length == 1 ? $"Its drive shines: from now on they see your {Which(lit[0])}, unless a rock hides it." : "Their drives shine: from now on they see them, unless a rock hides them.", true); // rule: m7-space-battle §31.7
    }
    bool Retreats(int ship) => OrderOf(ship)?.Kind == Rules.SpaceOrderKind.Retreat;
    /// <summary>The waypoints of a retreat, and as the last one the place at its edge as soon as the rules have found the way there.</summary>
    void Points(Rules.SpaceOrder o, Rules.Plan plan, int without, bool full)
    {
        var points = o.Points; bool taken = !_want.Contains(o) && !_newest.ContainsKey(o.Ship); if (taken) points = Left(o.Ship); else if (plan != null && without == 0) points = points.Add(SpaceLog.Mm(Place(plan.Rest))); else without--;
        if (points.Length > (taken || plan != null && without == 0 ? 1 : 0)) Points(points, o.Ship, full, without, 1); // the edge alone needs no number
    }
    string LeavesIn(int at) => at < 0 ? null : $"Leaves in {Math.Max(0, Mathf.CeilToInt(at * SpaceLog.Tenth - _clock))} s";
    /// <summary>The line about the button: what it does, and how long that takes, before the click.</summary>
    string OnLeave()
    {
        var can = _chosen.Where(i => _view.Ship(i) is { CannotLeave: null }).ToArray(); if (can.Length == 0) return $"Retreat. {Why(_view.Ship(_chosen[0])?.CannotLeave ?? "")}: it cannot leave."; if (can.All(Retreats)) return $"Retreat. The {Named()} {(_chosen.Count == 1 ? "is" : "are")} leaving{can.Count(Shines) switch { 0 => "", 1 => ", and they see its drive", _ => ", and they see their drives" }}; any other order keeps {(_chosen.Count == 1 ? "it" : "them")} here.";
        int last = _shown == null || _shown.Ways.Length < can.Length ? -1 : _shown.Ways.Any(w => w.LeavesAt < 0) ? -1 : _shown.Ways.Max(w => w.LeavesAt); string gone = last < 0 ? "" : $" {(can.Length == 1 ? "Gone" : "The last one is gone")} in {Mathf.CeilToInt(last * SpaceLog.Tenth - _clock)} s.";
        return $"Retreat. To the edge of the field, and out of the battle.{gone}{can.Count(Shines) switch { 0 => "", 1 => " Its drive shines: they see it, unless a rock hides it.", _ => " Their drives shine: they see them, unless a rock hides them." }}{(can.Any(i => !Set(i).IsEmpty) ? " Shift: after its waypoints." : "")}";
    }
    /// <summary>A ship the escort is about: with the order to leave its drive gives it away. rule: m7-space-battle §31.7</summary>
    bool Shines(int ship) => _view.Data.Params.GuardedShine && _view.Scene.Task is { Kind: Rules.SpaceTaskKind.Escort } task && task.Ships.Contains(ship);
    /// <summary>The pointer is on the button: what it would order is shown before the click, as everything else is.</summary>
    bool OnRetreat => _ready && !Over && _overPanel && _orderBar.At(Pointer) is { Name: "Retreat" or "home" };

    /// <summary>With the pointer on the button, or while the battle stands because the ship is dying, once a second: the rules play the way out ahead with what the player sees, and say whether the ship lives until it jumps. It takes a moment, so it is worked out beside the picture. rule: m7-space-battle §30.6 (order 87)</summary>
    void AskTooLate()
    {
        if (_lateAsk is { IsCompleted: true } told) { _lateAsk = null; if (told.IsCompletedSuccessfully) Take(told.Result); } if (!OnRetreat && !Pleads) { _tooLate.Clear(); _lateAt = -9; return; } if (_lateAsk != null || _real - _lateAt < 1) return;
        _lateAt = _real; var view = _view; int[] ships = _chosen.Where(i => view.Ship(i) is { CannotLeave: null } s && (Hurt(s) || _dying.Contains(i)) && !Retreats(i)).ToArray(); (int, bool)[] Asks() => [.. ships.Select(i => (i, Rules.WayOut.TooLate(view, i)))]; if (ByHand > 0) Take(Asks()); else _lateAsk = System.Threading.Tasks.Task.Run(Asks);
        void Take((int Ship, bool Late)[] all) { _tooLate.Clear(); foreach (var (ship, late) in all) if (late) _tooLate.Add(ship); _lateTold = _lateAt; }
    }
    /// <summary>Only of a ship that has lost a quarter of its hull: 155 retreats played out to the end, "too late" was right 15 times of 18 about those and 3 times of 10 about the others (order 87). Of 49 big ships that were dying when it said so, 8 got away all the same (69-the-big-night/records/time-to-decide.txt): so "hardly", not "not".</summary>
    public static bool Hurt(Rules.ShipView s) => s.Hull * 4L <= s.Class.HullMilli * 3L;
    readonly HashSet<int> _tooLate = new(); float _lateAt = -9, _lateTold = -9; /* when it was asked last, and when that was whose answer is here */ System.Threading.Tasks.Task<(int, bool)[]> _lateAsk;
    /// <summary>"It will hardly live that long.", in amber after the line about the button.</summary>
    string Doomed()
    {
        var late = _chosen.Where(i => _tooLate.Contains(i) && !Retreats(i)).ToArray(); if (late.Length == 0) return ""; return _chosen.Count == 1 ? "It will hardly live that long." : late.Length == _chosen.Count ? "They will hardly live that long." : late.Length == 1 ? $"The {_log.Ships[late[0]].Class} will hardly live that long." : $"{late.Length} of them will hardly live that long.";
    }

    readonly Dictionary<int, int> _lateHome = new(); float _lateHomeAt = -9; System.Threading.Tasks.Task<(int, bool)[]> _lateHomeAsk; const float LateAgain = 2; const int LateStays = 3; // seconds of the battle; so many times in a row the forecast must say that it lives after all
    /// <summary>The same for one that has been sent off: whoever pressed R read "Leaving, 81 s" over a ship that was dead 15 s later (River of Stone as a stranger). Asked every two seconds while it is on its way and hurt; said at the first yes and taken back after the third no in a row. Counted over 84 battles (records/leaving-too-late.txt): two yeses warned later and were no surer, and with a shorter memory the words came and went over the same ship.</summary>
    void AskLateHome()
    {
        bool stands = _host.Paused; if (_lateHomeAsk is { IsCompleted: true } told) { _lateHomeAsk = null; if (told.IsCompletedSuccessfully) Take(told.Result); }
        if (Over || Watching || _lateHomeAsk != null) return; var view = _view; int[] ships = Own().Where(s => s.CannotLeave == null && s.HeldBy == null && Hurt(s) && Retreats(s.Id)).Select(s => s.Id).ToArray(); foreach (int gone in _lateHome.Keys.Except(ships).ToArray()) _lateHome.Remove(gone);
        bool fresh = ships.Any(i => !_lateHome.ContainsKey(i)); if (ships.Length == 0 || !fresh && (stands || Math.Abs(_clock - _lateHomeAt) < LateAgain)) return; _lateHomeAt = _clock; if (stands) ships = [.. ships.Where(i => !_lateHome.ContainsKey(i))]; /* while the battle stands the answer stays the same: once for each. "It will hardly live that long" stood on the button before R, and "Leaving, 46 s" as long as he looked at it afterwards (its critic) */ (int, bool)[] Asks() => [.. ships.Select(i => (i, Rules.WayOut.TooLate(view, i)))]; if (ByHand > 0) Take(Asks()); else _lateHomeAsk = System.Threading.Tasks.Task.Run(Asks);
        void Take((int Ship, bool Late)[] all) { foreach (var (ship, late) in all) _lateHome[ship] = late ? LateStays : Math.Max(0, _lateHome.GetValueOrDefault(ship) - 1); }
    }
    /// <summary>This one is on its way out and will hardly live so long.</summary>
    public bool HardlyHome(int ship) => _lateHome.GetValueOrDefault(ship) > 0 && Retreats(ship);

    // ---------------------------------------------------------------- who is leaving

    /// <summary>A ship that leaves. Seconds: until it is gone; NaN: nobody can say. Counts: its jump drive counts them; else they are the rules' own forecast (Sure) or what the player could measure himself.</summary>
    readonly record struct Going(float Seconds, bool Counts, bool Sure, bool Edge = false, string Held = null) // Held: it wants to and cannot, a field or a beam keeps it here, and no second passes for it (order 93); Edge: it does not want to, the closing edge takes it (SpaceCommand.Front)
    {
        /// <summary>How the count stands, 0 to 1.</summary>
        public float Share(float whole) => Math.Clamp(1 - Seconds / whole, 0, 1);
        public bool Kept => Held != null;
        public string Words => Held ?? (Edge ? $"The edge reaches it in {Math.Max(1, Mathf.CeilToInt(Seconds))} s" : Counts ? $"Jumps in {Math.Max(0, Mathf.CeilToInt(Seconds))} s" : float.IsNaN(Seconds) ? "Leaving" : Sure ? $"Leaves in {Mathf.CeilToInt(Seconds)} s" : $"Leaves in about {Math.Max(1, Mathf.RoundToInt(Seconds / 5)) * 5} s");
    }
    float CountsFor => _view.Data.Params.JumpTicks * SpaceLog.Tenth;

    /// <summary>The class of our ship whose field lies over that enemy: the nearest one with its field up.</summary>
    string FieldOver(Rules.ShipView foe) => _view.Ships.Where(o => o.Side == Side && o.Field is { Power: > 0 }).OrderBy(o => Apart(o, foe)).Select(o => o.Class.Name).FirstOrDefault(); static float Apart(Rules.ShipView a, Rules.ShipView b) => Place(a.Motion).DistanceTo(Place(b.Motion));
    /// <summary>The seconds until that tick, as the player counts them.</summary>
    int Until(int tick) => Math.Max(1, (tick - _view.Tick + 9) / 10);
    Going? Goes(int ship)
    {
        if (_view.Ship(ship) is not { } s) return null; if (s.Side == Side) { if (!Retreats(ship)) return Reached(s); } else if (!s.Leaving) return null;
        if (KeptHere(s)) return new Going(float.NaN, false, true, Held: s.Side == Side ? s.HeldBy == null && _view.FreeAt >= 0 ? $"Held, free in {Until(_view.FreeAt)} s" : "Held, cannot jump" : s.HeldBy == null && _view.LetsGoAt >= 0 ? $"Your field lets it go in {Until(_view.LetsGoAt)} s" : s.HeldBy is int by ? $"Held by your {_log.Ships[by].Class}" : FieldOver(s) is { } over ? $"Pinned by your {over}" : "Pinned: it cannot jump");
        int at = !_newest.ContainsKey(ship) ? s.LeavesAt : _held.TryGetValue(ship, out var w) ? w.LeavesAt : -1; if (at >= 0) { float left = Math.Max(0, at * SpaceLog.Tenth - _clock); return new Going(left, left <= CountsFor, true); }
        return new Going(s.Side == Side ? float.NaN : Measured(s), false, false);
    }

    /// <summary>What wants to leave cannot: a beam holds it, or a field that this side knows of. rule: m7-space-battle §21.1, §22.4</summary>
    bool KeptHere(Rules.ShipView s) => s.HeldBy != null || s.JumpHeld != Rules.JumpHold.None || (s.Side == Side ? _view.Trapped != null : s.LeavesAt < 0 /* its count runs: nobody has caught it, §21.8 */ && _view.Ships.Any(o => o.Side == Side && o.Field is { Power: >= 1000 } && !ShotOut(o)));

    /// <summary>What is measured in this picture, before it is told: for the checks.</summary>
    public float MeasuredNow(int ship) => _measured.TryGetValue(ship, out var m) ? m.At - _clock : float.NaN;
    readonly Dictionary<int, float> _saidGone = new(); /* the moment that is told: it stays, so that the seconds run down like a clock, until the measured one is really another; "leaves in about 35, 25, 30, 35 s" stood there */
    readonly Dictionary<int, (float At, float When)> _measured = new(); const int Ways = 36; const float Settles = 4, TurnCosts = 0.3f; // directions that are tried; seconds in which the measured moment follows what is seen; how much of the time of a turn is lost: most of it the ship gathers speed as well. Measured over 23 ships that left, 2026-12-24: 95 in 100 right to a fifth
    /// <summary>In how many seconds an enemy that leaves will have come to the edge and jumped, as a player with a ruler and a watch would find it: by the soonest way out from where it is, how it lies and how fast it flies.</summary>
    float Measured(Rules.ShipView s)
    {
        float top = Rules.Flight.TopSpeed(s.Class, s.Systems[(int)Rules.SpaceSystem.Engines]) / 1e5f, bow = Mathf.DegToRad(Degrees(s.Motion.H)), edge = (_view.Scene.RadiusMm - _view.Data.Params.EdgeM * 1000L) / 1000f; if (top <= 0) return float.NaN;
        var at = new Vector2(s.Motion.Xmm, s.Motion.Ymm) / 1000; var goes = new Vector2(s.Motion.VX, s.Motion.VY) / 1e5f; float quarter = s.Class.QuarterTicks * SpaceLog.Tenth, burn = s.Class.BurnTicks * SpaceLog.Tenth;
        float gone = _clock + CountsFor + (at.Length() >= edge ? 0 : Enumerable.Range(0, Ways).Min(Takes)); if (_measured.TryGetValue(s.Id, out var before)) gone = Mathf.Lerp(before.At, gone, 1 - MathF.Exp((before.When - _clock) / Settles)); _measured[s.Id] = (gone, _clock); if (!_saidGone.TryGetValue(s.Id, out float said) || Math.Abs(said - gone) > Math.Max(3, 0.15f * (gone - _clock))) _saidGone[s.Id] = said = gone; gone = said; return Math.Max(CountsFor + Math.Max(0, _view.Scene.HotUntil(s, _view.Data.Params) * SpaceLog.Tenth - _clock), gone - _clock); // no jump drive counts while it is hot. rule: m7-pursuit §C4
        float Takes(int i) // to the edge that way at top speed, and what it loses until it has turned there and is as fast
        {
            float turn = i * Mathf.Tau / Ways; var way = new Vector2(MathF.Sin(bow + turn), MathF.Cos(bow + turn)); float along = at.Dot(way);
            return (MathF.Sqrt(Math.Max(0, along * along + edge * edge - at.LengthSquared())) - along) / top + Math.Max(0, 1 - goes.Dot(way) / top) * burn / 2 + TurnCosts * quarter * Math.Abs(Mathf.AngleDifference(0, turn)) / (Mathf.Pi / 2);
        }
    }

    /// <summary>For the checks: what stands at a ship that leaves, or null.</summary>
    public string LeaveWords(int ship) => Goes(ship)?.Words; public float LeaveSeconds(int ship) => Goes(ship)?.Seconds ?? float.NaN;
    readonly Dictionary<int, Rect2> _leaveAt = new(); /// <summary>For the checks: where it stands on the field in this picture.</summary>
    public IReadOnlyDictionary<int, Rect2> LeaveBoxes => _leaveAt; readonly Dictionary<int, float> _closed = new(); /// <summary>For the checks: how far the ring round a ship has closed whose jump drive counts, and what the list says of a ship.</summary>
    public IReadOnlyDictionary<int, float> Closed => _closed;

    /// <summary>The seconds at every ship that leaves, and once its jump drive counts a thin ring that closes with the count. And at a ship that a beam holds, who holds it; at one that will not last, the keys that send it away.</summary>
    void DrawLeaving()
    {
        _leaveAt.Clear(); _closed.Clear(); if (Over) return; foreach (var v in _view.Ships)
        {
            var s = _s.Ships[v.Id]; string held = v.HeldBy is int by ? $"Held by {(Yours(by) ? "your" : "the")} {_log.Ships[by].Class}" : null; var goes = Goes(v.Id); string call = held == null ? ShipCall(v.Id) : null; if (!Here(s) || goes == null && held == null && call == null) continue; var going = goes ?? default; bool counts = held == null && going.Counts, byEdge = going.Edge || going.Kept; var at = s.Flight.Place(_clock); float edge = SpaceScene.SideRing(s), r = edge - 9 * Pixel(), rim; if (r < s.Long * RingWide) r = edge * (s.Long > 600 ? 1.07f : 1) + 8 * Pixel(); rim = Math.Max(r, edge); var ink = s.You ? Way * 1.4f : Foe * 1.6f;
            if (counts) { _closed[v.Id] = going.Share(CountsFor); float from = Mathf.DegToRad(_eye.Turn), to = Mathf.Tau * going.Share(CountsFor); _over.Circle(at, r, ink * 0.22f, 1.4f); if (to > 0.03f) _over.Circle(at, r, ink, s.You ? 2.6f : 3.4f, from, from + to); }
            if (held == null && call == null && s.You && !counts && !byEdge && !NearlyOut(v.Id) || !InPicture(v.Id)) continue; // his own: the seconds stand at the end of its way, as long as that is not in its ring
            // above the ring; below it, and then beside it, where a name or a panel lies there
            string text = held ?? call ?? going.Words; float k = Tall, wide = SpacePane.Wide(text, Mathf.RoundToInt(Letters * k)), tall = rim * Mathf.Sin(Mathf.DegToRad(SpaceLook.Slant)) / Pixel(), broad = rim / Pixel(); var mid = Screen(at); var blocks = Taken().Concat(_edge.Select(e => e.Box)).Concat(BarLine.HasArea() ? [BarLine.Grow(30 * k)] : []).ToArray(); /* "Barricade will not last" stood right over the two lines of the stop, like their heading (the critic) */
            var places = new[] { mid + new Vector2(0, -tall - 12 * k), mid + new Vector2(0, tall + 26 * k), mid + new Vector2(broad + 14 * k + wide / 2, 8 * k), mid + new Vector2(-broad - 14 * k - wide / 2, 8 * k), mid + new Vector2(0, tall + 58 * k), mid + new Vector2(0, -tall - 40 * k), mid + new Vector2(broad + 14 * k + wide / 2, -22 * k), mid + new Vector2(-broad - 14 * k - wide / 2, -22 * k), mid + new Vector2(broad + 14 * k + wide / 2, 38 * k), mid + new Vector2(-broad - 14 * k - wide / 2, 38 * k), mid + new Vector2(0, tall + 90 * k), mid + new Vector2(0, -tall - 70 * k) }; bool Fits(Vector2 p) { var b = Covers(p, text, true); return new Rect2(Vector2.Zero, GetViewportRect().Size).Encloses(b) && !blocks.Any(o => o.Intersects(b)) && !_leaveAt.Values.Concat(_whens.Values).Any(o => o.Intersects(b)); } bool Free(Vector2 p) => Fits(p) && !_nameBoxes.Any(o => o.Intersects(Covers(p, text, true)));
            // nor on another ship, nor close beside its ring: words there are read as that one's. Of three Bonds sent home side by side, "Leaves in 19 s" of the first lay across the hull of the third, which left in 18 s (River of Stone, played by hand)
            var others = _s.Ships.Where(o => o.Index != v.Id && Here(o)).Select(o => (At: Screen(o.Flight.Place(_clock)), Far: SpaceScene.SideRing(o) / Pixel())).ToArray(); bool Clear(Vector2 p, float share) { var b = Covers(p, text, true); return !others.Any(o => b.HasPoint(o.At) || o.At.DistanceTo(o.At.Clamp(b.Position, b.End)) < o.Far * share); } bool Clean(Vector2 p) => Free(p) && Clear(p, 1.2f);
            int n = _leavePlace.TryGetValue(v.Id, out int stood) && stood >= 0 && Free(places[stood]) && Clear(places[stood], 0.9f) ? stood : Array.FindIndex(places, Clean) is >= 0 and var clean ? clean : Array.FindIndex(places, Free); _leavePlace[v.Id] = n;
            // it looks out from behind a panel, or others crowd it: the nearest room there is, on a name before nowhere
            Vector2? Near(Func<Vector2, bool> good) => Enumerable.Range(16, 20 * 16).Select(i => mid + Vector2.FromAngle(i % 16 * Mathf.Pi / 8) * (i / 16 * 20 * k)).Where(good).Select(p => (Vector2?)p).FirstOrDefault();
            if ((n >= 0 ? places[n] : Near(Free) ?? Near(Fits)) is not { } there) continue;
            Say(there, text, call != null || s.You && held == null && HardlyHome(v.Id) ? Red : held != null || going.Kept ? s.You ? Orange : Blue : s.You && !byEdge ? Blue : Orange); _leaveAt[v.Id] = Covers(there, text, true);
        }
    }
    /// <summary>The end of its way out is so near in this picture that words there would lie on the ship.</summary>
    bool NearlyOut(int ship) => Retreats(ship) && PlanOf(ship) is { } plan && (Screen(Place(plan.Rest)) - Screen(_s.Ships[ship].Flight.Place(_clock))).Length() < SpaceScene.SideRing(_s.Ships[ship]) / Pixel() + 60 * Tall;
    readonly Dictionary<int, int> _leavePlace = new(); // where the words stood in the last picture: they do not jump to and fro

    // ---------------------------------------------------------------- the news

    readonly HashSet<int> _wantsOut = new();
    /// <summary>Which of the enemies in sight have begun to leave, or have thought better of it. By what is seen, not by the event: one can have begun while nobody saw it.</summary>
    void Leavers() { foreach (var s in _view.Ships) if (s.Side != Side && s.Leaving != _wantsOut.Contains(s.Id)) { if (s.Leaving) _wantsOut.Add(s.Id); else _wantsOut.Remove(s.Id); BeginsTo(s.Id, s.Leaving); } }
    readonly List<int> _leavers = new(); string _leaveLine; float _leaveSaid = -9; const float Together = 3; // seconds: ships that begin to leave so soon after one another are one line
    /// <summary>"The Rake is leaving.", "The Rake and 2 Wasps are leaving.": enemies in sight that have begun to. A side that can hurt nobody any more has its own line already.</summary>
    void BeginsTo(int ship, bool on)
    {
        if (!on) { _measured.Remove(ship); _saidGone.Remove(ship); } if (Yours(ship) || _view.Helpless == 1 - Side) return; bool goesOn = _leaveLine != null && _clock - _leaveSaid < Together; if (!goesOn && on) _leavers.Clear(); if (on) { if (!_leavers.Contains(ship)) _leavers.Add(ship); _leaveSaid = _clock; } else if (!_leavers.Remove(ship)) return;
        _news.RemoveAll(n => n.Text == _leaveLine); if (_leavers.Count == 0) { _leaveLine = null; return; } var all = _leavers.OrderByDescending(i => _log.Ships[i].Length).ToArray(); Put(all[0], _leaveLine = $"{Listed(all)} {(all.Length == 1 ? "is" : "are")} leaving.", true);
    }
    /// <summary>It has jumped. The scene draws how; whoever saw it reads it.</summary>
    List<int> _gone = []; string _goneLine; float _goneSaid = -9;
    void HasLeft(int ship)
    {
        _away.Add(ship); _news.RemoveAll(n => n.Ship == ship && n.Text == _leaveLine); if (!_ready) return; if (Yours(ship)) { Put(ship, $"Your {Which(ship)} has left the field.", true); return; }
        if (_clock - _goneSaid > Together) (_gone, _goneLine) = ([], null); _gone.Add(ship); _goneSaid = _clock; _news.RemoveAll(n => n.Text == _goneLine); Put(ship, _goneLine = $"{Listed(_gone)} got away.", true); // several within three seconds are one line
    }

    /// <summary>"Your Mandate lost an engine, 2 of 4 left": how lame it is now, and when it is dead in the water. rule: m7-space-battle §4.8</summary>
    void Lame(int ship, int hits)
    {
        bool own = Yours(ship), big = _log.Ships[ship].Armoured; string who = $"{(own ? "Your" : "The")} {Which(ship)}"; _news.RemoveAll(n => n.Ship == ship && n.Text.StartsWith(who + " lost an engine", StringComparison.Ordinal));
        if (hits >= 4) Put(ship, $"{who}{(who.EndsWith('s') ? "'" : "'s")} engines are dead.", own && big); else Put(ship, $"{who} lost an engine, {4 - hits} of 4 left.", false);
    }

    /// <summary>"The Mandate's jump drive is hit: one more and it cannot jump." Only of the ships that have to get away. rule: m7-space-battle §31.7</summary>
    void Drive(int ship, int hits)
    {
        string whose = $"{(Yours(ship) ? "Your" : "The")} {Which(ship)}{(Which(ship).EndsWith('s') ? "'" : "'s")} jump drive"; int more = Rules.SpaceDamage.Broken - hits; _news.RemoveAll(n => n.Ship == ship && n.Text.StartsWith(whose, StringComparison.Ordinal));
        Put(ship, more <= 0 ? $"{whose} is broken." : $"{whose} is hit: {(more == 1 ? "one more" : $"{Said(more)} more")} and it cannot jump.", more <= 0 && Yours(ship));
    }

    // two small ones sit within 45 degrees of straight astern and nearer than 2.5 km: from there they shoot the engines out. The line stays until none is left within 60 degrees and 3 km. rule: m7-space-battle §19.7, 67-the-raid D3
    const float BehindDegrees = 45, BehindFar = 2500, LooseDegrees = 60, LooseFar = 3000; readonly Dictionary<int, string> _behind = new();
    /// <summary>"3 Wasps behind your Mandate": it stands in the news until they are gone or dealt with. It is their line: a click goes to the nearest of them, two fingers attack it.</summary>
    void Behind()
    {
        if (!Over) foreach (var s in _view.Ships.Where(s => s.Side == Side && s.Class.Armoured).ToArray())
        {
            var foes = _view.Ships.Where(f => f.Side != Side && f.Class.Small && !f.Leaving).Select(f => (f.Id, Far: Place(f.Motion).DistanceTo(Place(s.Motion)), Off: Math.Abs(180 - Math.Abs(Degrees(Rules.SpaceMath.Delta(s.Motion.H, Facing(Place(s.Motion), Place(f.Motion)))))))).ToArray(); bool stands = _behind.TryGetValue(s.Id, out string line);
            var near = foes.Where(f => stands ? f.Off < LooseDegrees && f.Far < LooseFar : f.Off < BehindDegrees && f.Far < BehindFar).OrderBy(f => f.Far).ThenBy(f => f.Id).ToArray(); if ((s.State & 4) != 0 || near.Length < (stands ? 1 : 2)) { if (stands) { _behind.Remove(s.Id); _news.RemoveAll(n => n.Text == line); } continue; }
            string text = $"{Capital(Counted(near.Select(f => _log.Ships[f.Id].Class), true))} behind your {Which(s.Id)}."; int at = stands ? _news.FindIndex(n => n.Text == line) : -1; _behind[s.Id] = text; if (at < 0) Put(near[0].Id, text, true); else _news[at] = (near.Any(f => f.Id == _news[at].Ship) ? _news[at].Ship : near[0].Id, text, _clock, true);
        }
        foreach (int gone in _behind.Keys.Where(i => Over || _view.Ship(i) == null).ToArray()) { _news.RemoveAll(n => n.Text == _behind[gone]); _behind.Remove(gone); }
    }

    // ---------------------------------------------------------------- the card at the end

    /// <summary>What the player has left behind on the field when the last enemy is gone, and what he has not: the title and one sentence. Driving them off is written like a victory (67-the-raid D4).</summary>
    (string Title, Color Ink, string Why) Ends(Rules.SpaceResult r)
    {
        if (r.Reason == Rules.SpaceEndReason.Task) return TaskEnds(r); if (Watching) return Watched(r); var (title, ink, why) = Beaten(r); return (TaskTitle(r, title), title == "Crippled" && Duty != null ? Ui.You : ink, why);
    }
    (string Title, Color Ink, string Why) Beaten(Rules.SpaceResult r)
    {
        bool won = r.Winner == Side; int[] Of(bool hand, bool dead) => _log.Ships.Where(s => s.Hand == hand && !StillWaits(s.Id) && _log.Deaths.Any(d => d.Ship == s.Id) == dead).Select(s => s.Id).ToArray(); var fled = Of(!won, false); bool saved = Saved(won ? 1 - Side : Side);
        string dead = won && _view.Ships.Where(s => s.Side == Side && s.Class.Armoured && (s.State & 4) != 0).Select(s => s.Id).ToArray() is { Length: > 0 } lame ? $" Your {_log.Ships[lame[0]].Class}'s engines are dead." : "";
        if (!won && r.Winner >= 0 && r.Reason == Rules.SpaceEndReason.Helpless && _away.Any(Yours) && _view.Ships.Where(s => s.Side == Side).All(s => Retreats(s.Id))) return saved ? ("You left the field", Look.Text, null) : ("You lost", Orange, null); // the rules end it when only small ones are still on their way out
        if (won && r.Reason == Rules.SpaceEndReason.Helpless && saved && fled.Length > 0) return dead != "" ? ("Crippled", Orange, $"{Listed(fled)} got away.{dead}") : (Drove, Ui.You, null); // the same for them
        if (r.Reason is not (Rules.SpaceEndReason.Left or Rules.SpaceEndReason.Destroyed) || r.Winner < 0 || fled.Length == 0) return (won ? "You won" : r.Winner < 0 ? "Nobody won" : "You lost", won ? Ui.You : r.Winner < 0 ? Look.Text : Orange, null); foreach (int i in fled) _away.Add(i); // nobody of that side is on the field any more: whoever is not destroyed has left, seen or not
        if (!won) { var lost = Of(true, true).Where(i => i != _gaveUp).ToArray(); string gone = lost.Length == 0 ? "" : $"{Listed(lost)} {(lost.Length == 1 ? "is" : "are")} lost."; return saved ? ("You left the field", Look.Text, $"{Listed(fled)} got away. {gone}".TrimEnd()) : ("You lost", Orange, $"{gone} {Listed(fled)} got away."); }
        if (!saved) return ("You won", Ui.You, GotAway(false) + dead);
        if (dead != "") return ("Crippled", Orange, $"{Listed(fled)} got away.{dead}"); var fell = Of(false, true).Where(i => i != _gaveUp).ToArray(); float hull = LastHull(fled.MaxBy(i => _log.Ships[i].Length)); var rest = fled.OrderByDescending(i => _log.Ships[i].Length).Skip(1).ToArray(); string badly = hull < 0.4f ? rest.Length == 0 ? $"{Listed(fled)} got away, badly hit." : $"{Listed([fled.MaxBy(i => _log.Ships[i].Length)])} got away, badly hit, and {Small(Listed(rest))} with it." : $"{Listed(fled)} got away.";
        return (Drove, Ui.You, badly + (fell.Length == 0 ? "" : $" You destroyed {Small(Listed(fell))}.")); static string Small(string s) => char.ToLowerInvariant(s[0]) + s[1..];
    }
    /// <summary>He holds the field, but whoever left it had more left than he has, by what the ships are worth and what is left of their hulls: then nobody was driven off, they broke it off (the Computer admiral lead, 29 December).</summary>
    string Drove { get { long left(int side, bool stays) => _host.Ended.Ships.Where(s => s.Side == side && (stays ? s.Fate == Rules.ShipFate.OnField : s.Fate is not (Rules.ShipFate.Destroyed or Rules.ShipFate.Waiting))).Sum(s => s.Class.Worth * 100L * Math.Max(0, s.Hull) / Math.Max(1, s.Class.HullMilli)); return left(1 - Side, false) > left(Side, true) ? "They broke off" : "You drove them off"; } }
    /// <summary>At least half of that fleet, by what its ships are worth in a battle, was not destroyed: then it has left the field, and else it has lost, whoever of it got away. Ruling of the Admiral, 2026-12-26.</summary>
    public bool Saved(int side) { var all = _host.Ended.Ships.Where(s => s.Side == side).ToArray(); return 2 * all.Where(s => s.Fate != Rules.ShipFate.Destroyed).Sum(s => s.Class.Worth) >= all.Sum(s => s.Class.Worth); }
    /// <summary>The state of its hull when the player saw it last, 1 to 0; 1 when he never did.</summary>
    float LastHull(int ship) { var rows = _log.Rows[ship]; for (int i = rows.Count - 1; i >= 0; i--) if (rows[i].There) return rows[i].Hull / Math.Max(1, _log.Ships[ship].Hull); return 1; }
}
