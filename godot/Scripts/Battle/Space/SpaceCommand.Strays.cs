using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The player's squadrons without a ship: those that came up from the planet, and those whose carrier is gone (board orders 92 and QA-246). Nobody they belong to can be chosen, so they are chosen themselves: one line for all of one kind, below the ships.
// They obey what the squadrons of a ship obey, and a right click too, because there is no ship that it could mean. rule: m7-space-battle §14.18
public partial class SpaceCommand
{
    enum Flock { Planet, Orphans }
    readonly List<int> _loose = new(); // the chosen ones, by number; the chosen ships stand in _chosen
    readonly Dictionary<int, int> _belongs = new(); // by squadron of the player's: the ship it belonged to a tick ago, -1: none
    readonly Dictionary<int, (Rules.SpaceOrder Order, int Tick)> _looseTold = new(); // orders the battle's view does not know yet
    readonly Dictionary<int, (string Words, int Tick)> _looseSays = new(); Flock[] _flocks = []; Flock? _flockOver; // what each of them says it does until the view knows the order; the lines that stand now, from above; the one under the pointer

    /// <summary>For the checks: the chosen squadrons without a ship; what the line of the planet's, or of those without a carrier, says above and below.</summary>
    public IReadOnlyList<int> ChosenLoose => _loose; public Vector2 FlockAt(bool planet) => _fleet.Named("flock", planet ? 0 : 1)?.Box.GetCenter() ?? new Vector2(-1, -1); public Key KeyOfFlock(bool planet) => Key.Key1 + KeyFor(planet ? Flock.Planet : Flock.Orphans); public Vector2 CraftAt(int unit) => Flying().FirstOrDefault(q => q.Id == unit) is { } q ? Screen(q.Way(_clock)) : new Vector2(-1, -1); public string FlockLine(bool planet) => _flockLines.GetValueOrDefault(planet ? Flock.Planet : Flock.Orphans) ?? ""; readonly Dictionary<Flock, string> _flockLines = new();
    bool Nobody => _chosen.Count == 0 && _loose.Count == 0; /// <summary>Only squadrons are chosen: a click means them.</summary>
    bool LooseAlone => _chosen.Count == 0 && _loose.Count > 0;
    string NoShip => _loose.Count > 0 ? "Squadrons cannot do that" : "Choose a ship first";

    bool Stray(Rules.FighterView f) => f.Side == Side && (f.Carrier < 0 || _view.Ship(f.Carrier) == null);
    IEnumerable<Rules.FighterView> Strays() => _view.Fighters.Where(Stray);
    Rules.FighterView StrayOf(int id) => _view.Fighters.FirstOrDefault(f => f.Id == id && Stray(f));
    Rules.FighterView[] Loose() => _loose.Select(StrayOf).Where(f => f != null).ToArray();
    static Flock KindOf(Rules.FighterView f) => f.Carrier < 0 ? Flock.Planet : Flock.Orphans;
    Rules.FighterView[] Of(Flock kind) => Strays().Where(f => KindOf(f) == kind).OrderBy(f => f.Id).ToArray();
    /// <summary>What it was told last, also while the battle stands.</summary>
    Rules.SpaceOrder ToldTo(Rules.FighterView f) => _looseTold.TryGetValue(f.Id, out var o) ? o.Order : f.Order;
    /// <summary>On its way to a ship that has room for it, called or by itself.</summary>
    bool HomeBound(Rules.FighterView f) => _looseTold.TryGetValue(f.Id, out var o) ? o.Order.Kind == Rules.SpaceOrderKind.Recall : f.LandsOn >= 0;
    /// <summary>The number key of a line, after those of the ships, so that no ship ever gets another one, and the same for the whole battle; below 0: there is none left for it.</summary>
    int KeyFor(Flock kind) => _numbered.Length + (kind == Flock.Orphans && _log.Crafts.Any(c => c.Hand && c.Carrier < 0) ? 1 : 0) is var n && n < 9 && Group(n).Length == 0 ? n : -1;
    /// <summary>Who has this number, when no ship has it and nobody is kept under it.</summary>
    IEnumerable<int> Of(int n) => new[] { Flock.Planet, Flock.Orphans }.Where(k => Of(k).Length > 0 && KeyFor(k) == n).SelectMany(Of).Select(f => f.Id);

    /// <summary>After every tick: who has landed on a ship belongs to that one now, and is chosen with it.</summary>
    void MindStrays()
    {
        foreach (int i in _looseTold.Where(t => t.Value.Tick < _view.Tick).Select(t => t.Key).ToArray()) _looseTold.Remove(i); foreach (int i in _looseSays.Where(t => t.Value.Tick < _view.Tick).Select(t => t.Key).ToArray()) _looseSays.Remove(i);
        foreach (var g in _view.Fighters.Where(f => f.Side == Side && _shipless.Contains(f.Id) && f.Carrier >= 0 && _view.Ship(f.Carrier) != null).GroupBy(f => f.Carrier).ToArray()) TellLanded(g.Key, g.ToArray());
        _shipless.Clear(); foreach (var f in _view.Fighters) if (f.Side == Side || Watching) { _belongs[f.Id] = f.Carrier; if (f.Carrier < 0 || _view.Ship(f.Carrier) == null) _shipless.Add(f.Id); }
    }
    readonly HashSet<int> _shipless = new(); // who had no ship a tick ago
    int BelongsTo(int craft) => _belongs.TryGetValue(craft, out int ship) ? ship : _log.Units[craft].Carrier;

    // ---------------------------------------------------------------- in words

    /// <summary>"from Navalia"; "without a carrier".</summary>
    string From(Flock kind, bool mine = true) => kind == Flock.Orphans ? "without a carrier" : CameFrom(mine ? Side : 1 - Side);
    /// <summary>Where the squadrons of this side came from that belong to no ship of the battle: the world below, or a harvester, which stays behind the field. A film and a battle of the test mode do not know. rule: m7-campaign-battles §Who stands where</summary>
    string CameFrom(int side)
    {
        if (Campaign == null) return "without a ship"; var none = Campaign.Squadrons.Where(q => (int)q.Side == side && Campaign.Ships.All(s => s.ObjectId != q.Carrier)).ToArray(); bool world = none.Any(q => q.Carrier == 0), harvester = none.Any(q => q.Carrier != 0);
        return world && harvester ? $"from {Campaign.Force.System} and the harvester" : harvester ? "from the harvester" : $"from {Campaign.Force.System}";
    }
    /// <summary>"5 Gleaners, 2 Threshers from Navalia"; when that is too long for the line, "11 squadrons from Navalia".</summary>
    string TitleOf(Flock kind, Rules.FighterView[] all, float room)
    {
        var came = _log.Crafts.Where(c => c.Hand && c.Carrier < 0 == (kind == Flock.Planet)).GroupBy(c => c.Class).ToDictionary(g => g.Key, g => g.Count()); string named = KindsOf(all.Select(f => f.Class.Name), came) + " " + From(kind); string many = $"{all.Length} squadrons "; return SpacePane.Wide(named) <= room ? named : SpacePane.Wide(many + From(kind)) <= room ? many + From(kind) : many + "without a ship";
    }
    /// <summary>"5 Gleaners, 2 Threshers"; with those that came, in their order, so that no name changes its place when one is shot down.</summary>
    public static string KindsOf(IEnumerable<string> classes, IReadOnlyDictionary<string, int> came = null) => string.Join(", ", classes.GroupBy(c => c).OrderByDescending(g => came?.GetValueOrDefault(g.Key) ?? g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Count()} {(g.Count() == 1 ? g.Key : g.Key == "Ox" ? "Oxen" : g.Key + "s")}"));
    /// <summary>What they do, the most of them first: "5 guard the Decree, 2 at the Barge".</summary>
    string FlockDoes(Flock kind, Rules.FighterView[] all, float room)
    {
        string Line(Func<string, string> say, bool all1)
        {
            var does = all.GroupBy(f => say(DoesOne(f))).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToArray();
            for (int n = does.Length; n > 0; n--) { int rest = does.Skip(n).Sum(g => g.Count()); string line = string.Join(", ", does.Take(n).Select(g => Do1(g.Count(), g.Key))) + (rest > 0 ? $", {rest} other{(rest == 1 ? "" : "s")}" : ""); if (SpacePane.Wide(line) <= room || n == 1 && !all1) return line; if (all1) return ""; } return "";
        }
        return Line(w => w, true) is { Length: > 0 } whole ? whole : Line(Short, false);
    }
    /// <summary>The same in a word or two, for a line that must name several groups: "5 wait, 4 land, 2 at the Ark" tells more than "5 wait for the Ark's shield, 6 others".</summary>
    static string Short(string does) => does switch { "coming home" or "land and wait" => "land", "circle there" => "circle", "fight squadrons" => "fight", _ when does.StartsWith("wait for ", StringComparison.Ordinal) => "wait", _ => does };
    readonly Dictionary<int, (long X, long Y)> _there = new(); // the place that a squadron was sent to and has reached
    string DoesOne(Rules.FighterView f)
    {
        string The(int unit) => unit < _log.Ships.Length ? $"the {_log.Ships[unit].Class}" : "squadrons"; if (_looseSays.TryGetValue(f.Id, out var said) && said.Tick >= _view.Tick) return said.Words; if (f.Prey >= 0) return "fight squadrons"; if (HomeBound(f)) return ToldTo(f)?.Kind == Rules.SpaceOrderKind.Recall ? "coming home" : "land and wait"; /* a bomber, told to strike a ship whose shield still holds, waits for that aboard */ switch (ToldTo(f))
        {
            case { Kind: Rules.SpaceOrderKind.Attack } o: return f.Waits ? $"wait for {The(o.Target)}'s shield" : $"at {The(o.Target)}";
            case { Kind: Rules.SpaceOrderKind.Move or Rules.SpaceOrderKind.Back or Rules.SpaceOrderKind.Stop, Points: { IsDefaultOrEmpty: false } to }: if (f.Motion is not { } m || Rules.SpaceMath.Length(m.Xmm - to[^1].X, m.Ymm - to[^1].Y) <= 2_000L * _view.Data.Params.FighterRingM) _there[f.Id] = to[^1]; return _there.TryGetValue(f.Id, out var at) && at == to[^1] ? "circle there" : "on their way"; // who was there once is there: they circle on wide curves
            case { Kind: Rules.SpaceOrderKind.Escort } o: return $"guard {The(o.Target)}";
        }
        return f.Guards >= 0 ? $"guard {The(f.Guards)}" : "circle";
    }
    /// <summary>": 7 of its squadrons fly on", for the line of news about a lost carrier.</summary>
    string FlyOn(int carrier) => _view.Fighters.Count(f => f.Side == Side && f.Carrier == carrier) is > 0 and int n ? $". {(n == 1 ? "One of its squadrons flies" : $"{n} of its squadrons fly")} on" : "";

    /// <summary>"4 Threshers from Navalia are aboard your Decree now": they stand in the line of that ship from then on, and nobody should look for them in the one below. One line of news for all that land there within a while.</summary>
    void TellLanded(int ship, Rules.FighterView[] those)
    {
        if (!_landed.TryGetValue(ship, out var all) || _clock - all.At > 30) all = (new(), _clock); all.Who.AddRange(those.Select(f => f.Class.Name)); _landed[ship] = (all.Who, _clock); if (Watching) return; string ends = $"aboard your {_log.Ships[ship].Class} now", text = $"{KindsOf(all.Who)} {(all.Who.Count == 1 ? "is" : "are")} {ends}.";
        int at = _news.FindLastIndex(n => n.Ship == ship && n.Text.Contains(ends)); if (at >= 0) _news[at] = _news[at] with { Text = text, At = _clock }; else Put(ship, text, false);
    }
    readonly Dictionary<int, (List<string> Who, float At)> _landed = new();

    /// <summary>A squadron is lost: whose it was, how many of those are left, and by which words the line of news is found that tells it already; null: it went down aboard its ship, and that ship's own line is enough.</summary>
    (int Ship, string Text, string About)? LostCraft(int unit)
    {
        int c = BelongsTo(unit), side = _log.Units[unit].Hand ? Side : 1 - Side; var those = _view.Fighters.Where(f => f.Side == side).ToArray();
        if (c >= 0 && !_shipless.Contains(unit)) { if (_view.Ship(c) == null) return null; int aboard = those.Count(f => f.Carrier == c); return (c, aboard == 0 ? $"Your {_log.Ships[c].Class}: the last squadron is lost" : $"Your {_log.Ships[c].Class}: squadron lost, {aboard} left", "squadron lost"); }
        var kind = c < 0 ? Flock.Planet : Flock.Orphans; if (c >= 0) _fellAlone.Add(unit); int left = those.Count(f => KindOf(f) == kind && (c < 0 || _view.Ship(f.Carrier) == null)); string about = $"squadron {From(kind, _log.Units[unit].Hand)}"; bool landed = c < 0 && left == 0 && those.Any(f => f.Carrier >= 0 && _log.Crafts[f.Id - _log.Ships.Length].Carrier < 0);
        return (-1, landed ? $"A {about} lost. The others are aboard your ships" : left == 0 ? $"The last {about} is lost" : $"A {about} lost, {left} left", about);
    }

    // ---------------------------------------------------------------- their lines, below the ships

    const float FlockWide = FleetWide - 84; static readonly Color Low = new("8b93ad");
    const float FlockAir = 14; float FlocksHigh => _flocks.Length == 0 ? 0 : _flocks.Length * (RowTwo + RowGap) + FlockAir; // a little air: they are no ships of the list above
    /// <summary>Which lines there are: while the pointer rests on the list none comes and none goes, or the ships would jump away from under it.</summary>
    void LayFlocks(bool inside) { if (inside && _flocks.Any(k => Of(k).Length > 0)) return; _flocks = [.. new[] { Flock.Planet, Flock.Orphans }.Where(k => Of(k).Length > 0)]; }
    float WriteFlocks(SpacePane p, float y, float gap, bool tight)
    {
        for (int n = _flocks.Length - 1; n >= 0; n--)
        {
            var kind = _flocks[n]; var all = Of(kind); int mine = all.Count(f => _loose.Contains(f.Id)); bool over = _flockOver == kind, chosen = mine > 0 && mine == all.Length, two = !tight || over || mine > 0; float high = two ? RowTwo : RowHigh; y -= high + gap; _spots.Add(new(new Rect2(0, y - gap / 2, FleetWide, high + gap), "flock", (int)kind));
            if (mine > 0) p.Fill(0, y - 3, p.Half(3), high + 2, chosen ? Ui.You : new Color(Ui.You, 0.4f)); if (KeyFor(kind) is >= 0 and int key) p.Words(16, y, (key + 1).ToString(), chosen ? Bright : Low); FlockMarks(p, kind, 34, y + 2); string title = all.Length == 0 ? $"No squadron {From(kind)} is left" : TitleOf(kind, all, FlockWide); p.Words(76, y, title, chosen || over ? Bright : Low);
            string does = all.Length == 0 ? "" : FlockDoes(kind, all, FlockWide); _flockLines[kind] = $"{title}. {does}"; if (two && does != "") p.Words(76, y + 18, does, chosen || over ? Look.Muted : new Color(Look.Muted, 0.7f));
        }
        return _flocks.Length == 0 ? y : y - (gap > 0 ? FlockAir : FlockAir / 2);
    }
    /// <summary>One mark for each, where a ship has its picture: a bomber with torpedoes is a point taller, a dot is one that is lost.</summary>
    void FlockMarks(SpacePane p, Flock kind, float x, float y)
    {
        const int Row = 6; int i = 0; foreach (int u in Enumerable.Range(_log.Ships.Length, _log.Crafts.Length).Where(u => _log.Units[u].Hand && BelongsTo(u) is var c && (kind == Flock.Planet ? c < 0 : c >= 0 && _view.Ship(c) == null)))
        {
            var f = StrayOf(u); if (f == null && kind == Flock.Orphans && !_fellAlone.Contains(u)) continue; if (i >= 4 * Row) return; float px = x + i % Row * 6, py = y + i / Row * 8; i++; if (f == null) { p.Fill(px + 1, py + 3, 2, 2, Look.Dim); continue; } float high = f.Torpedoes > 0 ? 6 : 4; p.Fill(px, py + 6 - high, 4, high, _loose.Contains(u) ? Pulse1 : Look.Soft);
        }
    }
    readonly HashSet<int> _fellAlone = new(); // shot down after their carrier was gone: those that were lost with it or before stand in nobody's line

    void OnFlock(Flock kind, InputEventMouseButton b)
    {
        if (b.ButtonIndex != MouseButton.Left) return; var all = Of(kind).Select(f => f.Id).ToArray(); _rowFrom = int.MaxValue; if (all.Length == 0) return; Restores(true); bool every = all.All(_loose.Contains);
        if (b.ShiftPressed && every) _loose.RemoveAll(all.Contains); else if (!b.ShiftPressed && every && _chosen.Count == 0 && _loose.Count == all.Length) LookAtLoose(); else { Choose(all, b.ShiftPressed); Did("choose"); }
    }
    /// <summary>The camera goes to where the chosen squadrons are.</summary>
    void LookAtLoose() { var at = Flying().Where(q => _loose.Contains(q.Id)).Select(q => q.Way(_clock)).ToArray(); if (at.Length == 0) return; Sends(); var mid = at.Aggregate(Vector3.Zero, (a, b) => a + b) / at.Length; _eye.Go(look: mid with { Y = 0 }); }
    IEnumerable<SpaceSquadron> Flying() => _s.Wing.All.Where(q => q.Flies(_clock));

    // ---------------------------------------------------------------- on the field

    /// <summary>The one without a ship under this point; -1: none.</summary>
    int StrayAt(Vector2 p) => FighterAt(p) is { You: true } q && StrayOf(q.Id) != null ? q.Id : -1;
    int[] StraysIn(Rect2 box) => [.. Flying().Where(q => q.You && box.HasPoint(Screen(q.Way(_clock))) && StrayOf(q.Id) != null).Select(q => q.Id)];
    void DrawLoose()
    {
        if (!Watching) foreach (var g in Strays().Where(f => f.Motion != null && (_host.Paused || Shows1 || _loose.Contains(f.Id))).GroupBy(f => (Goal: HomeBound(f) ? null : LeadsTo(ToldTo(f)), Chosen: _loose.Contains(f.Id))).ToArray())
        {
            if (g.Key.Goal is not var (kind, target, x, y)) continue; var from = Flying().Where(q => g.Any(f => f.Id == q.Id)).Select(q => q.Way(_clock)).ToArray(); if (from.Length == 0) continue; var way = new List<Vector3> { from.Aggregate(Vector3.Zero, (a, b) => a + b) / from.Length }; float strong = g.Key.Chosen ? 0.75f : 0.3f, ring = _view.Data.Params.FighterRingM;
            if (target >= 0) way.Add(target >= _log.Ships.Length ? Vector3.Inf : _view.Ship(target) != null ? Lifted(target) : LostAt(target) is { } mark ? Place(mark.Motion) : Vector3.Inf); else foreach (var (px, py) in Ahead1(g.First())) way.Add(SpaceLog.Place(px, py)); if (way.Count < 2 || !way[^1].IsFinite()) continue;
            if (target < 0) _ink.Circle(way[^1], ring, Way * (strong * 0.6f), 1); for (int i = 1; i < way.Count; i++) if (i > 1 || way[0].DistanceTo(way[1]) > ring * 1.5f) _ink.Line(way[i - 1], way[i], Way * strong, 1.1f); // a straight line, not the way they will fly: that one changes with every turn of an enemy. rule: m7-space-battle §14.2
        }
        foreach (var q in Flying()) if (q != _fighter && _loose.Contains(q.Id)) { var at = q.Way(_clock); var nose = q.Nose(_clock); float turn = MathF.Atan2(nose.X, -nose.Z), r = Math.Max(q.Drawn * 0.65f, 11 * Pixel()); for (int i = 0; i < 4; i++) { float mid = turn + i * Mathf.Pi / 2; _over.Circle(at, r, White * (_host.Paused ? 1 : 0.6f), 1.3f, mid - 0.35f, mid + 0.35f); } }
    }

    /// <summary>What an order leads to: a ship, or a place; null: nowhere that a line could show.</summary>
    static (Rules.SpaceOrderKind Kind, int Target, long X, long Y)? LeadsTo(Rules.SpaceOrder o) => o switch { { Kind: Rules.SpaceOrderKind.Attack or Rules.SpaceOrderKind.Escort } => (o.Kind, o.Target, 0, 0), { Kind: Rules.SpaceOrderKind.Move, Points: { IsDefaultOrEmpty: false } to } => (o.Kind, -1, to[^1].X, to[^1].Y), _ => null };

    // ---------------------------------------------------------------- what they are told

    void Tell(IEnumerable<Rules.FighterView> all, Func<Rules.FighterView, Rules.SpaceOrder> what) { foreach (var f in all.ToArray()) Send(what(f)); }
    /// <summary>Their lines answer in the moment of the click.</summary>
    void FlocksSay(IReadOnlyCollection<Rules.FighterView> those, string words) { foreach (var f in those) _looseSays[f.Id] = (words, _view.Tick); }

    /// <summary>A right click: the chosen squadrons without a ship attack, guard or go there, beside whatever the chosen ships do. False: there are none, or it means the ships alone.</summary>
    bool SendLoose(Vector2 p, bool add)
    {
        var all = Loose(); if (all.Length == 0 || _backing || _turns || Over || Watching) return false; int mark = _rightMark > -2 ? _rightMark : EdgeAt(p), on = mark >= 0 ? mark : add ? -1 : Under(p) is >= 0 and int hull ? hull : MarkAt(p) is >= 0 and int left ? left : Aims(p); if (mark >= 0 && _view.Ship(mark) == null && LostAt(mark) == null) return false;
        if (on >= 0 && Mine(on)) { Tell(all, f => Rules.SpaceOrder.Escort(f.Id, on)); FlocksSay(all, $"go to guard the {_log.Ships[on].Class}"); _rings.Add((default, _real, false, on)); }
        else if (on >= 0)
        {
            bool seen = _view.Ship(on) != null, again = _chosen.Count == 0 && seen && all.All(f => ToldTo(f) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == on); var go = again || !seen ? all : all.Where(f => ToldTo(f) is not { Kind: Rules.SpaceOrderKind.Attack } o || o.Target != on).ToArray(); // told a second time they go in, shield or not: not when the click was for the ships beside them
            Tell(go, f => Rules.SpaceOrder.Attack(f.Id, on) with { Hunts = !seen }); if (go.Length > 0) FlocksSay(go, !seen ? $"go to look for the {_log.Ships[on].Class}" : again ? $"go in at the {_log.Ships[on].Class} now" : $"go for the {_log.Ships[on].Class}"); _rings.Add(seen ? (default, _real, true, on) : (Known(on) with { Y = 0 }, _real, true, -1));
        }
        else if (!add && mark < 0 && FoeCraftAt(p) is { } craft) { Tell(all, f => Rules.SpaceOrder.Attack(f.Id, craft.Id)); FlocksSay(all, $"go for the {craft.Kind.Name}s"); _rings.Add((craft.Way(_clock), _real, true, -1)); }
        else if (!add && Unknown(p) is { } heard) { Tell(all, f => Rules.SpaceOrder.Towards(f.Id, heard.Number)); FlocksSay(all, "go and look"); _rings.Add((Ground(p), _real, false, -1)); }
        else if (Lead() is { } lead) { var go = all.Where(f => !HomeBound(f)).ToArray(); Tell(go, f => Rules.SpaceOrder.Escort(f.Id, lead.Id)); FlocksSay(go, $"go along with the {lead.Class.Name}"); } // chosen together with ships they go along with them, as the squadrons of a carrier do: sent to the place alone they are there a minute before the first ship, and nobody covers them
        else { var to = SpaceLog.Mm(Ground(p)); Tell(all, f => Rules.SpaceOrder.Move(f.Id, [.. add ? Ahead1(f) : [], to])); FlocksSay(all, add ? "go there after that" : "go there"); _rings.Add((Ground(p), _real, false, -1)); }
        if (_chosen.Count == 0) { Did(on < 0 ? "move" : Mine(on) ? "escort" : "attack"); Sent(); } else _ordered = true; return true;
    }
    /// <summary>The biggest of the chosen ships that can still fly; null: only squadrons are chosen.</summary>
    Rules.ShipView Lead() => _chosen.Select(i => _view.Ship(i)).Where(s => s != null).OrderBy(s => (s.State & 4) != 0).ThenByDescending(s => s.Class.LengthMm).ThenBy(s => s.Id).FirstOrDefault();
    /// <summary>The places of its order that it has not reached yet.</summary>
    ImmutableArray<(long X, long Y)> Ahead1(Rules.FighterView f) => ToldTo(f) is { Kind: Rules.SpaceOrderKind.Move, Points: { IsDefaultOrEmpty: false } to } ? _looseTold.ContainsKey(f.Id) ? to : to[Math.Min(f.Leg, to.Length - 1)..] : [];

    // ---------------------------------------------------------------- home: a ship with a free place takes them, and they are its squadrons from then on

    /// <summary>The ships of the player with free places, those already promised to squadrons on their way taken off.</summary>
    (Rules.ShipView Ship, int Free)[] Berths() => [.. Own().Select(s => (s, _view.FreePlaces(s) + Strays().Count(f => f.LandsOn == s.Id && !HomeBound(f)))).Where(b => b.Item2 > 0)]; // and who was just told to stay out gives its place back
    int FreeBerths() => Math.Max(0, Berths().Sum(b => b.Free) - Strays().Count(f => HomeBound(f) && f.LandsOn < 0));
    /// <summary>The ships on which these land that are on their way.</summary>
    Rules.ShipView[] LandOn(IEnumerable<Rules.FighterView> all) => [.. all.Where(HomeBound).Select(f => f.LandsOn).Where(i => i >= 0).Distinct().Select(i => _view.Ship(i)).Where(s => s != null)];
    /// <summary>Who lands when there is not room for all: whoever has shot away its torpedoes, then whoever is hurt most.</summary>
    Rules.FighterView[] Landing(Rules.FighterView[] all) => [.. all.Where(f => !HomeBound(f)).OrderBy(f => f.Torpedoes >= (f.Class.Fighter?.Torpedoes ?? 0)).ThenBy(f => f.Hull / (float)f.Class.HullMilli).ThenBy(f => f.Id).Take(FreeBerths())];
    IEnumerable<Can> LooseButtons()
    {
        var all = Loose(); if (all.Length == 0) yield break; yield return new("Come home", Key.L, SpaceIcons.Home, On: AllHome(all), Not: !all.Any(HomeBound) && FreeBerths() == 0);
        yield return new("Strike", Key.K, SpaceIcons.Strike, On: _strikes, Works: StruckBy(all) >= 0 ? 1 : -1);
    }
    /// <summary>Everybody for whom there is a place is on the way to it.</summary>
    bool AllHome(Rules.FighterView[] all) => all.Any(HomeBound) && Landing(all).Length == 0;
    /// <summary>Those for whom there is a place land.</summary>
    void CallLoose() { var go = Landing(Loose()); Tell(go, f => Rules.SpaceOrder.Recall(f.Id)); FlocksSay(go, "come home"); }
    /// <summary>Only squadrons without a ship are chosen: they land, or, when they are on their way already, they stay out.</summary>
    void LooseHome()
    {
        var all = Loose(); if (AllHome(all)) { var back = all.Where(HomeBound).ToArray(); Tell(back, f => Rules.SpaceOrder.Stop(f.Id)); FlocksSay(back, "stay out"); Sent(); return; }
        if (Landing(all).Length == 0) { Refuse("No ship of yours has a free place", Pointer); return; } CallLoose(); Sent();
    }
    const float HuntersKm = 3; // as the rules have it (SpaceBattle.HuntersMm): an enemy squadron so near to one of them or to the hull of its ship can fire at it on its way in
    /// <summary>Enemy squadrons are what shoots them down on the way home, hardly ever a ship (order 186, counted): so those are what the button warns of, as far as the player sees them. How many of them are so near.</summary>
    int Hunters(Rules.FighterView[] all, Rules.ShipView[] to) => _view.Fighters.Count(e => e.Side != Side && e.Motion is { } m && (to.Any(s => ToHull(m, s) < HuntersKm) || all.Any(f => f.Motion is { } at && Apart(m, at) < HuntersKm)));
    static float Apart(in Rules.Motion a, in Rules.Motion b) => Rules.SpaceMath.Length(a.Xmm - b.Xmm, a.Ymm - b.Ymm) / 1e6f;
    /// <summary>From there to the line along the middle of this ship, km.</summary>
    static float ToHull(in Rules.Motion m, Rules.ShipView s)
    {
        float turn = s.Motion.H / 1e6f * Mathf.Pi / 180, half = s.Class.LengthMm / 2e6f; var bow = new Vector2(MathF.Sin(turn), MathF.Cos(turn)); var off = new Vector2((m.Xmm - s.Motion.Xmm) / 1e6f, (m.Ymm - s.Motion.Ymm) / 1e6f);
        return off.DistanceTo(bow * Math.Clamp(off.Dot(bow), -half, half));
    }
    string LooseHomeWords()
    {
        var all = Loose(); var to = Berths().Select(b => b.Ship).ToArray(); int lands = Landing(all).Length, home = all.Count(HomeBound); if (lands == 0 && LandOn(all) is { Length: > 0 } on) to = on; bool one = all.Length == 1; string where = to.Length == 1 ? $"the {to[0].Class.Name}" : one ? "one of your ships" : "your ships";
        string near = Hunters(all, to) is > 0 and var foes ? $" {(foes == 1 ? "An enemy squadron is" : "Enemy squadrons are")} near: {(one || home + lands == 1 ? "it" : "some")} may be shot down on the way." : "";
        if (home > 0 && lands == 0) return (home == all.Length ? $"Come home. {(one ? "It lands" : "They land")} on {where}." : $"Come home. {home} of {all.Length} land{(home == 1 ? "s" : "")} on {where}, there is no room for more.") + near + $" Click: {(home == 1 ? "it stays" : "they stay")} out.";
        if (lands == 0) return "Come home. No ship of yours has a free place."; return (lands < all.Length - home ? $"Come home. There is room for {lands} of them on {where}. The others go on." : $"Come home. {(one ? "It lands" : "They land")} on {where} and {(one ? "belongs" : "belong")} to {(to.Length == 1 ? "it" : "them")} from then on.") + near;
    }

    // ---------------------------------------------------------------- at the pointer

    /// <summary>What a right click does while only squadrons without a ship are chosen.</summary>
    (string, string, bool)? OnLoose()
    {
        if (!_right && _under < 0 && FighterAt(_mouse) is { You: true }) return null; /* its name stands there */ bool learns = Learns && !_right; if (_under >= 0 && !Mine(_under) && _view.Ship(_under) is { Shield: > 0, Uncovered: false }) { int told = Loose().Count(f => ToldTo(f) is { Kind: Rules.SpaceOrderKind.Attack } o && o.Target == _under); if (told == _loose.Count) return ("Go in now", "shield or not", false); if (told > 0) return ("Strike", "they wait for its shield", false); } /* what this click does, also in the pause, when the view does not know the first one yet: SendLoose */ if (_under >= 0) return learns && _host.Paused && !Mine(_under) ? ("Two-finger tap", $"strike the {_log.Ships[_under].Class}", false) : OnStrike(); if (FoeCraftAt(_mouse) is { } craft) return ("Strike", $"the {craft.Kind.Name} squadron", false);
        if (MarkAt(_right ? _pressed : _mouse) is >= 0 and int lost) return ("Look for it", $"the {_log.Ships[lost].Class}", false); if (Unknown(_mouse) is { } heard) return ("Go and look", Big(heard.Size), false); string go = Input.IsKeyPressed(Key.Shift) ? "Then go there" : "Go there";
        return learns && (_host.Paused || !_ordered) ? ("Two-finger tap", $"{They} there", false) : _right || _host.Paused ? (go, _loose.Count == 1 ? "and circle" : "and circle together", false) : null;
    }
    /// <summary>The enemy squadron under this point, when only squadrons are chosen: they can go for it, a ship cannot.</summary>
    SpaceSquadron FoeCraftAt(Vector2 p) => LooseAlone && Under(p) < 0 && FighterAt(p) is { You: false } q && _view.Fighters.Any(f => f.Id == q.Id && f.Side != Side) ? q : null;
}
