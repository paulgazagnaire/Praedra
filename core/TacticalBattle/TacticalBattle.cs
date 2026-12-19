using Praedra.Core.Battle;
using Praedra.Core.Clock;

namespace Praedra.Core.TacticalBattle;

/// <summary>
/// The played space battle: real time in 100 ms ticks on an octagon lattice, today's gun model on 1 s beats, orders in and events out.
/// First slice (Step 2 of the rules lead's brief): grid, debris, deployment, move with waypoints and facing, attack, behaviours, sight and fog,
/// guns, destruction, retreat by order, interdiction and Hold beams, closing field, flagship, result, scripted admiral, views and events.
/// Fighters and carriers (Step 3), specials (Step 4). rule: m7-battle-tactical (whole sheet).
/// </summary>
public sealed partial class TacticalBattle
{
    private const int Hand = 0, Coll = 1;
    private static Side SideOf(int s) => s == Hand ? Side.Hand : Side.Collective;
    private static int Si(Side s) => s == Side.Hand ? Hand : Coll;

    private sealed class Rec { public U A = null!; public WeaponKind W; public long Dmg; public long Pct = 100; } // Pct: the played-battle scale, applied after deflection

    private sealed class U
    {
        public int Id; public int S; public TClass C = null!; public int Fleet;
        public Tile Anchor; public int Facing; public List<Tile> Tiles = new();
        public long Hull, HullMax, Shield;
        public int[] Hits = new int[5];
        public Behaviour Beh;
        public UnitEnd End = UnitEnd.OnField;
        /// <summary>In the battle and on the field: not destroyed or gone, and not docked in a hangar.</summary>
        public bool OnField => End == UnitEnd.OnField && !Docked;
        /// <summary>In the battle (on the field or docked).</summary>
        public bool InBattle => End == UnitEnd.OnField;
        // fighters. rule: m7-battle-tactical §13
        public bool Docked; public int Carrier = -1; public bool HadCarrier; public int Wing = -1;
        public int Torps; public int FireBeat; public int LaunchLeft = -1; public int DockLeft = -1; public bool AutoLaunched;
        public Tile Dest; public int Engage = -1;
        // orders
        public OrderKind Kind; public bool Auto;
        public List<Tile> Waypoints = new();
        public int FinalFacing = -1; public int Target = -1;
        public List<Tile> Path = new(); public int PathIdx;
        public Tile PlanAim; public bool HasPlanAim;
        public bool WaitedForGoal; // its Move waited for an own ship passing over its goal (§7.5)
        public int Assailant = -1, AssailedTick = int.MinValue / 2; // the enemy capital ship that last hit it hardest, and when (§12 self-defence)
        public bool SelfDefence; public bool HasPost; public Tile Post; public int PostFacing = -1; // a Defensive ship closing on its assailant, and where it stood
        public Tile DefenceFrom; // where its self-defence began (the leash's centre)
        public bool OrderedUnderFire; // an order of its own while being hit: self-defence waits until the ship is quiet again (§12)
        public Tile Claim; public bool HasClaim; // the firing position this ship's Attack plan has taken (no other ship of its side plans it)
        public int SpeedCap;
        // motion
        public bool Stepping; public Tile StepFrom, StepTo; public int StepCost, Progress;
        public bool Turning; public int TurnFrom, TurnTo, TurnLeft, TurnTotal;
        public List<Tile> Reserved = new();
        public int Wait; public bool BlockedNoted; public bool LegPlanned; public bool NeedReplan; public bool Chase; public Tile SightAnchor = new(int.MinValue, 0); public int SightFacing = -1;
        public int Countdown = -1; public Tile Edge; public bool HasEdge; public int EdgeTries;
        public bool Backing; public bool ReplanAfterBack; // backing one hex astern, boxed in (Admiral on QA-154 A)
        public int JumpWait; public bool JumpNow; // a retreating carrier: ticks waited for its wing after the countdown; told to jump now (QA-152)
        // specials. rule: m7-battle-tactical §14.4, §15
        public bool Interdicting; public bool FieldLive; public Compass Hint; public int HintTick;
        public int HeldBy = -1; public int Holding = -1; public int HoldTick; public bool CountBlocked;
        // guns
        public bool Covering; public bool CoverSeen; // covering its fleet's withdrawal; the enemy has been told (rule: §16.4.11)
        public int LastShot; public int RevealUntil = -1; public int[] Cool = Array.Empty<int>(); public int LastHitBeat = int.MinValue / 2;
        public int[] ArcTarget = { -1, -1, -1, -1 }; public int[] ArcBeat = new int[4];
        public List<Rec> Recs = new();
        // stats
        public long DealtShield, DealtHull, TakenShield, TakenHull, DealtToSquadrons, TakenFromShips; public int Shots, ShotsHit, Deflected, Kills, LeftTick = -1;
        public long HullRatio => HullMax <= 0 ? 0 : Math.Clamp(Hull * 1000 / HullMax, 0, 1000);
        public bool Moving => Stepping || Turning || PathIdx < Path.Count;
    }

    private readonly TacticalParams _p;
    private readonly TacticalData _d;
    private readonly TacticalMath _m;
    private readonly BattleParams _bp = new();
    // today's dice and thresholds, read from the same sources as the New battle. rule: m4-battle-new §8 step 4b.6
    private readonly NewBattleParams _np = new();
    /// <summary>NewBattleParams.ShieldGeneratorMinPercent as a whole percent (the floor of the shield-generator roll). A test checks it is whole.</summary>
    private int ShieldGeneratorMinPercent => (int)_np.ShieldGeneratorMinPercent;
    private readonly TacticalSetup _setup;
    private readonly GameRng _rng;
    private Field _field = null!;
    private readonly List<U> _u = new();
    private readonly bool[] _north = new bool[2];
    private readonly bool[] _attacker = new bool[2];
    private readonly bool[] _startedWithShips = new bool[2];
    private readonly ITacticalAdmiral?[] _admiral = new ITacticalAdmiral?[2];
    private int[] _occ = Array.Empty<int>(), _res = Array.Empty<int>();
    private bool[][] _knownDebris = { Array.Empty<bool>(), Array.Empty<bool>() };
    private readonly bool[][] _seen = new bool[2][];
    private readonly SortedDictionary<int, MarkerView>[] _markers = { new(), new() };
    private readonly int[] _closed = new int[2], _nextClose = new int[2], _lastShot = new int[2];
    private readonly bool[] _closingActive = new bool[2];
    // the tick each side's quiet clock may start: its first sighting of an enemy, or its travel allowance. rule: m7-battle-tactical §17.2
    private readonly int[] _clockFrom = new int[2];
    /// <summary>The closing clock of each attacker side counts from no earlier than this tick (held at the current tick while an enemy interdiction field is on). rule: m7-battle-tactical §17.2</summary>
    private readonly int[] _quietFloor = { int.MinValue / 2, int.MinValue / 2 };
    private readonly bool[] _blockedByInterdiction = new bool[2];
    private readonly bool[] _brokeOff = new bool[2];   // the side announced it is breaking off (told to itself)
    private readonly BreakOffReason[] _breakReason = new BreakOffReason[2]; // why (rule: §16.5.8)
    private readonly int[] _breakHit = { -1, -1 };     // the enemy capital ship it names (-1 none)
    private readonly bool[] _breakSeen = new bool[2];  // ...and the enemy has been told, on first sight of one of its leaving ships
    private readonly bool[] _breakHitDead = new bool[2]; // the breaking side saw the named ship destroyed (its own knowledge, not true state)
    /// <summary>Per side: enemy units it has seen at least once, and enemy units it saw destroyed. Only for what a break-off notice may name. rule: m7-battle-tactical §16.5.8 (fog)</summary>
    private readonly bool[][] _everSeen = new bool[2][], _sawDestroyed = new bool[2][];
    private readonly int[] _trapUnit = { -1, -1 };      // per trapped side: the enemy field its single interdiction entry points to (-1 none). rule: §15.4
    private readonly Compass[] _trapHint = new Compass[2];
    private readonly int[] _trapTick = new int[2];
    private readonly int[] _trapStart = new int[2];   // tick the first field came on against the side: refreshes count from here
    private bool _hidingEnded;
    private readonly List<(int Fleet, int Side, int Leadership)> _fleets = new();
    private readonly Dictionary<(int, int), int> _flagship = new(); // (side, fleet) -> unit id; lookup only, iterated never
    private readonly List<(long Seq, int Side, TacticalOrder O)> _pending = new();
    private readonly List<(int Tick, Side Side, TacticalOrder O)> _log = new();
    private readonly List<(TacticalEvent E, int Mask)> _events = new();
    private readonly int[] _cursor = new int[3];
    private long _seq;
    private int _firstSight = -1, _firstShot = -1, _forcedOut;
    private bool _endedByCap;
    private int _hulksFrom = -1, _hulkSide = -1; // the stretch in which one side has only hulks left and the other can hurt them (QA-155)
    private int _noFightFrom = -1; // first beat of the current stretch in which no unit can hurt any enemy (Admiral on QA-154 B)
    private int[] _zoneDepth = new int[2];
    // wing ids: a carrier's launched squadrons take the carrier's id; squadrons that start launched take WingBase + side; SetWing takes new ones
    private const int WingBase = 1 << 20;
    private int _nextWing;

    public int Tick { get; private set; }
    /// <summary>Work done by the path searches so far: searches started and tile-heading states taken off their queues. A deterministic
    /// cost measure for the suite (QA-156: the wall-clock speed test runs alone). Never part of the state hash.</summary>
    public long PathSearches { get; private set; }
    public long PathStates { get; private set; }
    /// <summary>Goal tests the path searches ran (each tile once per search; an attack's goal test is the dearest part of a search).</summary>
    public long PathGoalTests { get; private set; }
    public Phase Phase { get; private set; } = Phase.Deployment;
    public TacticalResult? Result { get; private set; }
    public int D => _field.D;
    public Field Field => _field;
    public Side? Owner => _setup.Owner;
    /// <summary>The order log (tick, side, order) of player orders: all a replay needs besides the setup. rule: m7-battle-tactical §11.1</summary>
    public IReadOnlyList<(int Tick, Side Side, TacticalOrder Order)> OrderLog => _log;
    public long Draws => _rng.Draws;
    /// <summary>The side left with only hulks while the other can hurt them, and the tick that stretch began; null when there is none. Read
    /// only, for the screen's warning before the hulk rule ends the battle (Admiral on #630). rule: m7-battle-tactical §17.3</summary>
    public (Side Side, int FromTick)? HulkStretch => _hulksFrom < 0 ? null : (SideOf(_hulkSide), _hulksFrom);
    /// <summary>A unit's class as a reader may know it: its own units and any enemy it has ever seen (null reader: the observer, every unit);
    /// null otherwise. Read only, for the screen's words on a unit it was told about but never drew: an enemy seen and destroyed in the same
    /// tick (Ponytail on #631: such a squadron must fold with the others, not get a line of its own). rule: m7-battle-tactical §18.4</summary>
    public string? KnownClassName(Side? reader, int id)
    {
        if (id < 0 || id >= _u.Count) return null;
        var u = _u[id];
        if (reader is not Side r) return u.C.Name;
        int s = Si(r);
        return u.S == s || _everSeen[s][id] || _sawDestroyed[s][id] ? u.C.Name : null;
    }

    private TacticalBattle(TacticalSetup setup, TacticalData data, TacticalParams p)
    {
        _setup = setup; _d = data; _p = p; _m = new TacticalMath(data, p);
        _rng = new GameRng(setup.BattleSeed);
    }

    /// <summary>
    /// Builds the field and the forces, places the attacker's set formation (and the defender's default one), and opens the deployment phase
    /// (a neutral system starts running at tick 0). rule: m7-battle-tactical §2.6, §5, §9, §18.1
    /// </summary>
    public static TacticalBattle Create(TacticalSetup setup, TacticalData? data = null, TacticalParams? p = null,
        ITacticalAdmiral? handAdmiral = null, ITacticalAdmiral? collectiveAdmiral = null)
    {
        p ??= new TacticalParams();
        data ??= TacticalData.Default;
        var b = new TacticalBattle(setup, data, p);
        b._admiral[Hand] = Make(setup.Hand.Commander, handAdmiral, Side.Hand);
        b._admiral[Coll] = Make(setup.Collective.Commander, collectiveAdmiral, Side.Collective);
        b.Build();
        // each admiral gets its own generator and read-only queries. rule: m7-battle-tactical §16.1
        for (int s = 0; s < 2; s++) b._admiral[s]?.Attach(new Ctx(b, s));
        return b;

        ITacticalAdmiral? Make(Commander c, ITacticalAdmiral? given, Side side) => c switch
        {
            Commander.Scripted => given ?? new ScriptedAdmiral(data, p),
            Commander.Computer => given ?? new ComputerAdmiral(data, p, side),
            Commander.ComputerV1 => given ?? new ComputerAdmiralV1(data, p, side),
            _ => null,
        };
    }

    // ================================================================== setup

    private void Build()
    {
        // units: capital ships of the Collective in setup order, then of the Hand; then squadrons in the same way (carrier order, then hangar
        // order; squadrons named as ships of their own last). rule: m7-battle-tactical §Tick order (ids)
        U New(int s, int f, TClass c, int hullPermille)
        {
            var u = new U
            {
                Id = _u.Count, S = s, C = c, Fleet = f, HullMax = c.HullMilli,
                Hull = Math.Max(1, c.HullMilli * Math.Clamp(hullPermille, 1, 1000) / 1000),
                Beh = (Behaviour)_p.DefaultBehaviour, Cool = new int[c.Batteries.Count], Torps = c.Torpedoes, Dest = new Tile(int.MinValue, 0),
            };
            u.Shield = c.ShieldPoolMilli * u.HullRatio / 1000; // rule: m4-battle-new §3.4 (shields start at the hull-scaled cap)
            _u.Add(u);
            return u;
        }
        var carriers = new List<(U Carrier, ShipSetup Setup)>();
        foreach (int s in new[] { Coll, Hand })
        {
            var ss = _setup.Of(SideOf(s));
            for (int f = 0; f < ss.Fleets.Count; f++)
            {
                var fl = ss.Fleets[f];
                _fleets.Add((f, s, fl.AdmiralLeadership));
                foreach (var sh in fl.Ships)
                {
                    var c = _d.Class(sh.ClassName);
                    if (c.IsSquadron) continue;
                    var u = New(s, f, c, sh.HullPermille);
                    if (sh.Squadrons is { Count: > 0 } sq)
                    {
                        if (sq.Count > c.FighterSquadrons) throw new ArgumentException($"{c.Name} carries {c.FighterSquadrons} squadrons, not {sq.Count}.");
                        carriers.Add((u, sh));
                    }
                }
            }
        }
        foreach (int s in new[] { Coll, Hand })
        {
            foreach (var (cu, sh) in carriers.Where(x => x.Carrier.S == s))
                foreach (var name in sh.Squadrons!)
                {
                    var c = _d.Class(name);
                    if (!c.IsSquadron) throw new ArgumentException($"{name} is not a squadron.");
                    // any carrier of the fleet's side, within its berths; the carrier's class may be the other side's (the test mode's
                    // mirrors) but the squadron must be the fleet side's own (Admiral, review of Step 3). rule: m7-battle-tactical §13.7
                    if (c.Side != (s == Hand ? 0 : 1)) throw new ArgumentException($"{name} does not fly for the {SideOf(s)}.");
                    var q = New(s, cu.Fleet, c, 1000);
                    q.Docked = true; q.Carrier = cu.Id; q.HadCarrier = true; q.Wing = cu.Id; q.Anchor = cu.Anchor;
                }
            var ss = _setup.Of(SideOf(s));
            for (int f = 0; f < ss.Fleets.Count; f++)
                foreach (var sh in ss.Fleets[f].Ships)
                {
                    var c = _d.Class(sh.ClassName);
                    if (c.IsSquadron) { var q = New(s, f, c, sh.HullPermille); q.Wing = WingBase + s; } // starts launched in the zone (Formation)
                }
        }
        _nextWing = WingBase + 2;
        for (int s = 0; s < 2; s++) _startedWithShips[s] = _u.Any(x => x.S == s && !x.C.IsSquadron);
        if (!_startedWithShips[Hand] && !_startedWithShips[Coll]) throw new ArgumentException("a battle needs at least one ship.");

        // who attacks, which edge. rule: m7-battle-tactical §9.1, §9.2
        if (_setup.Owner is Side owner)
        {
            int def = Si(owner), att = 1 - def;
            _attacker[att] = true;
            _north[att] = _setup.AttackerNorth; _north[def] = !_setup.AttackerNorth;
        }
        else
        {
            _attacker[Hand] = _attacker[Coll] = true; // neutral: both are attackers (Admiral Q12)
            _north[Coll] = _setup.AttackerNorth; _north[Hand] = !_setup.AttackerNorth;
        }

        // field. rule: m7-battle-tactical §2.6
        int foot = _u.Where(x => !x.C.IsSquadron).Sum(x => x.C.FootprintTiles);
        int dia = _setup.Diameter > 0 ? Math.Clamp(_setup.Diameter + (_setup.Diameter & 1), _p.FieldMin, _p.FieldMax) : Field.DiameterFor(foot, _p, _setup.Owner != null);
        int pct = _setup.DebrisPercent >= 0 ? _setup.DebrisPercent : _p.DebrisPercent;
        var master = DebrisMaster.Build(_setup.FieldSeed, pct, _p);
        int R = dia / 2, z = Math.Max(_p.ZoneMin, (dia + _p.ZoneDivisor - 1) / _p.ZoneDivisor);
        _zoneDepth[Hand] = _zoneDepth[Coll] = z;
        var crop = master.Where(m => Field.InDisc(m.T, R) && !InZoneRows(m.T, R, z, true) && !InZoneRows(m.T, R, z, false)).ToList();
        // the two zones must be joined: remove whole pieces, highest number first. rule: m7-battle-tactical §5.3
        while (true)
        {
            var f = new Field(dia, crop);
            if (ZonesJoined(f, z) || crop.Count == 0) { _field = f; break; }
            int top = crop.Max(c => c.Piece);
            crop = crop.Where(c => c.Piece != top).ToList();
        }
        int n = _field.Size;
        _occ = new int[n]; _res = new int[n];
        _knownDebris = new[] { new bool[n], new bool[n] };
        for (int s = 0; s < 2; s++)
        {
            _seen[s] = new bool[_u.Count];
            _everSeen[s] = new bool[_u.Count]; _sawDestroyed[s] = new bool[_u.Count];
            _lastSeen[s] = new (Tile, int, long, long, int)[_u.Count];
            // the owner knows the whole layout. rule: m7-battle-tactical §6.6
            if (_setup.Owner is Side o && Si(o) == s) foreach (var t in _field.DebrisTiles) _knownDebris[s][_field.Idx(t)] = true;
        }

        // deployment. rule: m7-battle-tactical §9.4 to §9.6
        for (int s = 0; s < 2; s++) Formation(s);
        foreach (var u in _u) Mark(u);
        foreach (var fl in _fleets) PickFlagship(fl.Side, fl.Fleet, -1);
        if (_setup.Owner is Side ow)
        {
            int def = Si(ow);
            // the defender sees the attacker's arrival positions and classes; they stay as last-seen markers. rule: m7-battle-tactical §9.5
            foreach (var u in _u.Where(x => x.S != def && x.OnField)) _markers[def][u.Id] = Marker(u, 0);
        }
        for (int s = 0; s < 2; s++) _clockFrom[s] = TravelAllowance(s);
        for (int s = 0; s < 2; s++)
            if (_setup.Of(SideOf(s)).ArrivesRetreating) // rule: m7-battle-tactical §9.7
                foreach (var u in _u.Where(x => x.S == s)) StartRetreat(u);
        Emit(new PhaseChanged(0, Phase.Deployment), 3);
        if (_setup.Owner == null) Begin();
    }

    /// <summary>Within z hex rows of the side's edge: a row is two half rows of the centre's southing 2r + q (the edge hex at 2R). rule: m7-battle-tactical §9.3</summary>
    private static bool InZoneRows(Tile t, int R, int z, bool north) => north ? t.South <= -2 * R + 2 * z - 1 : t.South >= 2 * R - 2 * z + 1;

    private bool InZone(int s, Tile t, int z) => _field.In(t) && InZoneRows(t, _field.Radius, z, _north[s]);

    private static bool ZonesJoined(Field f, int z)
    {
        int R = f.Radius;
        var seen = new bool[f.Size];
        var q = new Queue<Tile>();
        foreach (var t in f.Tiles) if (InZoneRows(t, R, z, true) && f.Open(t)) { seen[f.Idx(t)] = true; q.Enqueue(t); }
        while (q.Count > 0)
        {
            var t = q.Dequeue();
            if (InZoneRows(t, R, z, false)) return true;
            for (int d = 0; d < Dirs.Count; d++)
            {
                var nt = t.Step(d);
                if (!f.Open(nt) || seen[f.Idx(nt)]) continue;
                seen[f.Idx(nt)] = true; q.Enqueue(nt);
            }
        }
        return false;
    }

    /// <summary>
    /// Set formation: ships by footprint (largest first), cost (highest first), id; anchors from the edge row inward, then |x|, then the right-hand
    /// side first (as seen from the field centre); one empty tile between ships; facing the centre; the zone grows a row when a ship fits nowhere.
    /// rule: m7-battle-tactical §9.4
    /// </summary>
    private void Formation(int s)
    {
        bool north = _north[s];
        int R = _field.Radius, z = _zoneDepth[s];
        int facing = north ? 3 : 0; // S for the north side, N for the south side
        // unarmed hulls (troop and cargo ships) first, so they stand at the back (Admiral, Step 6.2: the cheapest-last order put a Bond in the
        // front row, where it died before anyone else); then footprint, cost, id. rule: m7-battle-tactical §9.4 (set formation)
        var ships = _u.Where(x => x.S == s && !x.C.IsSquadron).OrderBy(x => x.C.HasWeapon ? 1 : 0).ThenByDescending(x => x.C.FootprintTiles).ThenByDescending(x => x.C.Cost).ThenBy(x => x.Id).ToList();
        var used = new HashSet<Tile>(); // membership only
        foreach (var u in ships)
        {
            while (true)
            {
                var cands = _field.Tiles.Where(t => InZone(s, t, z))
                    .OrderBy(t => north ? t.South : -t.South).ThenBy(t => Math.Abs(t.X)).ThenBy(t => north ? -t.X : t.X).ToList();
                bool placed = false;
                foreach (var a in cands)
                {
                    var foot = Foot(u.C, a, facing);
                    if (foot.Any(t => !InZone(s, t, z) || !_field.Open(t))) continue;
                    if (foot.Any(t => used.Any(x => Field.Steps(x, t) <= 1))) continue;
                    u.Anchor = a; u.Facing = facing; u.Tiles = foot;
                    foreach (var t in foot) used.Add(t);
                    placed = true; break;
                }
                if (placed) break;
                if (z >= R) throw new InvalidOperationException($"no room on the field for {u.C.Name}");
                z++;
            }
        }
        // squadrons that start launched: on the zone's tiles in the same order, up to the room of each tile for the side (4 on a ship's
        // tile, 8 alone). rule: m7-battle-tactical §4.5, §9.4
        var count = new Dictionary<Tile, int>(); // lookup only
        foreach (var q in _u.Where(x => x.S == s && x.C.IsSquadron && !x.Docked))
        {
            while (true)
            {
                bool placed = false;
                foreach (var a in _field.Tiles.Where(t => InZone(s, t, z)).OrderBy(t => north ? t.South : -t.South).ThenBy(t => Math.Abs(t.X)).ThenBy(t => north ? -t.X : t.X))
                {
                    if (!_field.Open(a)) continue;
                    int room = used.Contains(a) ? _p.SquadronsWithCapital : _p.SquadronsAlone;
                    count.TryGetValue(a, out int k);
                    if (k >= room) continue;
                    count[a] = k + 1;
                    q.Anchor = a; q.Facing = facing; q.Tiles = new List<Tile> { a }; q.Dest = a;
                    placed = true; break;
                }
                if (placed) break;
                if (z >= R) throw new InvalidOperationException($"no room on the field for {q.C.Name}");
                z++;
            }
        }
        _zoneDepth[s] = z;
    }

    /// <summary>The hexes a hull covers with its anchor and facing: Edict a line of 3 along the facing, harvester its hex and the ring of 6. rule: m7-battle-tactical §4.1</summary>
    private static List<Tile> Foot(TClass c, Tile a, int facing)
    {
        switch (c.Footprint)
        {
            case Footprint.Line3:
                return new List<Tile> { a.Step(Dirs.Opposite(facing)), a, a.Step(facing) };
            case Footprint.Ring7:
                var l = new List<Tile>(7) { a };
                for (int d = 0; d < Dirs.Count; d++) l.Add(a.Step(d));
                return l;
            default:
                return new List<Tile> { a };
        }
    }

    /// <summary>Ends deployment; the clock starts at tick 0. rule: m7-battle-tactical §9.5</summary>
    public void Begin()
    {
        if (Phase != Phase.Deployment) return;
        // the defender's admiral places its ships while Place orders are still accepted. rule: m7-battle-tactical §9.5, §16.1
        if (_setup.Owner is Side ow && _admiral[Si(ow)] is ITacticalAdmiral da) da.Deploy(View(ow), new Sink(this, ow));
        Phase = Phase.Running;
        for (int s = 0; s < 2; s++) _nextClose[s] = _p.ClosingQuietTicks;
        Emit(new PhaseChanged(0, Phase.Running), 3);
        UpdateSight();
    }

    // ================================================================== occupancy

    private void Mark(U u)
    {
        if (u.C.IsSquadron) return;
        foreach (var t in u.Tiles) _occ[_field.Idx(t)] = u.Id + 1;
    }

    private void Unmark(U u)
    {
        foreach (var t in u.Tiles) if (_field.In(t) && _occ[_field.Idx(t)] == u.Id + 1) _occ[_field.Idx(t)] = 0;
        Unreserve(u);
    }

    private void Unreserve(U u)
    {
        foreach (var t in u.Reserved) if (_field.In(t) && _res[_field.Idx(t)] == u.Id + 1) _res[_field.Idx(t)] = 0;
        u.Reserved.Clear();
    }

    private void Reserve(U u, IEnumerable<Tile> tiles)
    {
        foreach (var t in tiles) { _res[_field.Idx(t)] = u.Id + 1; u.Reserved.Add(t); }
    }

    /// <summary>Free for u: open, no other capital ship on it or reserving it, not closed for u's side. rule: m7-battle-tactical §7.4</summary>
    private bool FreeFor(U u, Tile t)
    {
        if (!_field.Open(t)) return false;
        int i = _field.Idx(t);
        if (_occ[i] != 0 && _occ[i] != u.Id + 1) return false;
        if (_res[i] != 0 && _res[i] != u.Id + 1) return false;
        return !Closed(t);
    }

    /// <summary>A closed row of half h (the attacker side h's half, counted from its edge). rule: m7-battle-tactical §17.2</summary>
    private bool ClosedIn(int h, Tile t) =>
        _attacker[h] && _closed[h] > 0 && InZoneRows(t, _field.Radius, _closed[h], _north[h]); // closed hex rows from the side's edge

    /// <summary>A closed row is out of bounds for every unit of either side: nobody enters it or plans a path through it (Admiral, QA-154).
    /// rule: m7-battle-tactical §17.2</summary>
    private bool Closed(Tile t) => ClosedIn(0, t) || ClosedIn(1, t);

    /// <summary>The row of half h that closes next: closed rows + 1 from that side's edge, not yet closed. rule: m7-battle-tactical §17.2 (QA-154)</summary>
    private bool NextRowIn(int h, Tile t) =>
        _attacker[h] && _closed[h] < _field.Radius && InZoneRows(t, _field.Radius, _closed[h] + 1, _north[h]) && !ClosedIn(h, t);

    /// <summary>A unit of side s stands (anchor) on the row of half h that closes next: s is told that row's countdown. rule: §17.2, §18.2 (QA-154)</summary>
    private bool OnNextRow(int s, int h) => _u.Any(x => x.S == s && x.OnField && NextRowIn(h, x.Anchor));

    /// <summary>Whether tile t is closed to side s once <paramref name="rows"/> rows of its edge have closed. rule: m7-battle-tactical §17.2</summary>
    private bool ClosedAfter(int s, int rows, Tile t)
    {
        if (rows <= 0) return false;
        int R = _field.Radius;
        return InZoneRows(t, R, rows, _north[s]); // closed hex rows from the side's edge. rule: m7-battle-tactical §17.2
    }

    /// <summary>
    /// For the screen: the tiles of a side's edge closed once <paramref name="rows"/> rows have closed (the view's ClosedRows gives the rows closed
    /// now; ClosedRows + 1 adds the row that closes next). Empty for a side that does not attack. Read-only. rule: m7-battle-tactical §17.2, §18.2
    /// </summary>
    public IReadOnlyList<Tile> ClosingTiles(Side side, int rows)
    {
        int s = Si(side);
        if (!_attacker[s] || rows <= 0) return Array.Empty<Tile>();
        return _field.Tiles.Where(t => InZoneRows(t, _field.Radius, rows, _north[s])).ToList(); // closed hex rows from the side's edge
    }

    // ================================================================== orders in. rule: m7-battle-tactical §11

    /// <summary>Queues an order for the next tick (applied at the start of the next <see cref="Step"/>; during deployment at once). Returns its sequence number.</summary>
    public long Submit(Side side, TacticalOrder order)
    {
        long seq = ++_seq;
        if (Phase == Phase.Ended) { Emit(new OrderRejected(Tick, seq, Reject.Ended), MaskOf(Si(side))); return seq; }
        if (Phase == Phase.Deployment)
        {
            if (order is PlaceOrder or SetBehaviourOrder) Apply(seq, Si(side), order);
            else Emit(new OrderRejected(Tick, seq, Reject.Deploying), MaskOf(Si(side)));
            return seq;
        }
        _pending.Add((seq, Si(side), order));
        return seq;
    }

    private void Apply(long seq, int s, TacticalOrder o)
    {
        string? why = Check(s, o);
        if (why != null) { Emit(new OrderRejected(Tick, seq, why), MaskOf(s)); return; }
        if (Phase == Phase.Running && _admiral[s] == null) _log.Add((Tick, SideOf(s), o));
        var units = o.Units.Distinct().OrderBy(x => x).Select(x => _u[x]).ToList();
        foreach (var u in units)
        {
            u.HasPost = false; // an order of its own: the self-defence post is forgotten. rule: m7-battle-tactical §12
            // given while it is being hit, the order wins over self-defence until the ship is quiet again (a Stop means stop; without this
            // the reflex came back the next beat and a ship stopped by its admiral crept on, beat by beat). rule: m7-battle-tactical §12
            if (o is not SetBehaviourOrder && !u.C.IsSquadron && UnderFire(u)) u.OrderedUnderFire = true;
        }
        switch (o)
        {
            case MoveOrder mo: ApplyMove(s, units, mo); break;
            case AttackOrder ao:
                foreach (var u in units)
                {
                    ClearOrder(u);
                    u.Kind = OrderKind.Attack; u.Target = ao.Target; u.Auto = false;
                    var t = _u[ao.Target];
                    // a target the unit cannot hurt yet is accepted; the side gets a notice. rule: m7-battle-tactical §11 (Admiral change 3)
                    if (!CanHurtNow(u, t)) Emit(new CannotHurtYet(Tick, u.Id, t.Id), MaskOf(s));
                }
                break;
            case SetBehaviourOrder bo: foreach (var u in units) { u.Beh = bo.Behaviour; if (u.Auto) ClearOrder(u); } break;
            case RetreatOrder ro:
                foreach (var u in units)
                {
                    // a second Retreat on a carrier already retreating: jump now, without waiting for its wing (Admiral on QA-152). rule: §14.3
                    if (u.Kind == OrderKind.Retreat && IsCarrier(u)) { u.JumpNow = true; continue; }
                    int k = ro.Edges == null ? -1 : IndexIn(ro.Units, u.Id);
                    StartRetreat(u, k >= 0 ? ro.Edges![k] : null);
                }
                break;
            case BreakOffOrder bo:
                // under fog: the breaking side is told now; the enemy only when it first sees one of the leaving ships (BreakOffSight; Admiral)
                if (!_brokeOff[s])
                {
                    _brokeOff[s] = true; _breakReason[s] = bo.Reason == BreakOffReason.Refused && HasHit(s) ? BreakOffReason.FiredAndLeft : bo.Reason;
                    // fog (Ponytail on #609): it may name only an enemy capital ship the side has seen, and "destroyed" only if it saw it die
                    _breakHit[s] = bo.Hit >= 0 && bo.Hit < _u.Count && _u[bo.Hit].S != s && !_u[bo.Hit].C.IsSquadron && (_everSeen[s][bo.Hit] || _markers[s].ContainsKey(bo.Hit)) ? bo.Hit : -1;
                    _breakHitDead[s] = _breakHit[s] >= 0 && _sawDestroyed[s][_breakHit[s]];
                    Emit(Notice(s, s), MaskOf(s));
                }
                break;
            case CoverWithdrawalOrder:
                foreach (var u in units)
                {
                    if (u.Covering) continue;
                    if (u.Kind == OrderKind.Retreat) ClearOrder(u);
                    u.Beh = Behaviour.Aggressive; u.Covering = true;
                    Emit(new CoveringWithdrawal(Tick, u.Id), MaskOf(s));
                }
                break;
            case StopOrder: foreach (var u in units) ClearOrder(u); break;
            case InterdictionOrder io: units[0].Interdicting = io.On; break; // events come with the specials step. rule: m7-battle-tactical §15.1
            case HoldBeamOrder ho:
                {
                    var h = units[0];
                    ClearOrder(h); // another order ends a hold; the specials step lets go. rule: m7-battle-tactical §15.2
                    if (ho.Target >= 0) { h.Kind = OrderKind.HoldBeam; h.Target = ho.Target; h.Auto = false; }
                    break;
                }
            case DefendOrder dfo:
                foreach (var q in units)
                {
                    ClearOrder(q);
                    q.Kind = OrderKind.Defend; q.Target = dfo.Ship; q.Auto = false;
                    SquadGo(q, AimTile(q.Anchor, _u[dfo.Ship]));
                }
                break;
            case RecallOrder ro:
                {
                    // the carrier's launched squadrons drop their orders and fly to it. rule: m7-battle-tactical §13.4
                    var c = _u[ro.Carrier];
                    foreach (var q in _u)
                        if (q.Carrier == c.Id && q.OnField && q.C.IsSquadron) { ClearOrder(q); q.Kind = OrderKind.Recall; PlanRecall(q); }
                    break;
                }
            case LaunchOrder lo:
                {
                    var c = _u[lo.Carrier];
                    if (c.LaunchLeft < 0) c.LaunchLeft = _p.LaunchTicks; // rule: m7-battle-tactical §13.1
                    c.AutoLaunched = true;
                    break;
                }
            case SetWingOrder:
                {
                    int w = _nextWing++; // rule: m7-battle-tactical §13.2 (split or merge)
                    foreach (var q in units) q.Wing = w;
                    break;
                }
            case PlaceOrder po:
                {
                    var u = units[0];
                    Unmark(u);
                    u.Anchor = po.Anchor; u.Facing = po.Facing; u.Tiles = Foot(u.C, po.Anchor, po.Facing);
                    Mark(u);
                    break;
                }
        }
    }

    /// <summary>What Step would answer to this order now (null = taken), without submitting it: the screen shows an order given while paused at
    /// once, and only if it will be taken. Reads only. rule: m7-battle-tactical §11</summary>
    public string? WouldReject(Side side, TacticalOrder o) => Phase == Phase.Ended ? Reject.Ended : Check(Si(side), o);

    private string? Check(int s, TacticalOrder o)
    {
        if (o is BreakOffOrder) return null;
        if (o.Units.Count == 0) return Reject.NoUnits;
        foreach (int id in o.Units)
        {
            if (id < 0 || id >= _u.Count || _u[id].S != s) return Reject.NotYours;
            if (!_u[id].InBattle) return Reject.Gone;
            // a squadron in a hangar takes only behaviour and wing orders. rule: m7-battle-tactical §11
            if (_u[id].Docked && o is not (SetBehaviourOrder or SetWingOrder)) return Reject.Docked;
        }
        switch (o)
        {
            case DefendOrder dfo:
                {
                    foreach (int id in o.Units) if (!_u[id].C.IsSquadron) return Reject.NotSquadron;
                    if (dfo.Ship < 0 || dfo.Ship >= _u.Count) return Reject.NotFriendlyCapital;
                    var sh = _u[dfo.Ship];
                    if (sh.S != s || sh.C.IsSquadron || !sh.OnField) return Reject.NotFriendlyCapital;
                    return null;
                }
            case RecallOrder ro:
                if (!IsCarrier(_u[ro.Carrier])) return Reject.NotCarrier;
                return _u.Any(q => q.Carrier == ro.Carrier && q.OnField && q.C.IsSquadron) ? null : Reject.NoneOut;
            case LaunchOrder lo:
                if (!IsCarrier(_u[lo.Carrier])) return Reject.NotCarrier;
                return _u.Any(q => q.Carrier == lo.Carrier && q.Docked && q.InBattle) ? null : Reject.NoneDocked;
            case SetWingOrder:
                foreach (int id in o.Units) if (!_u[id].C.IsSquadron) return Reject.NotSquadron;
                return null;
            case InterdictionOrder io:
                return _u[io.Ship].C.GravityWell > 0 ? null : Reject.NoGravityWell; // rule: m7-battle-tactical §15.1
            case HoldBeamOrder ho:
                {
                    // rule: m7-battle-tactical §15.2 (Today: power 6+, counter 0, a smaller capital ship)
                    var h = _u[ho.Ship];
                    if (h.C.HoldBeamPower < _p.HoldBeamMinPower || h.C.HoldBeamReach <= 0) return Reject.PowerTooLow;
                    if (ho.Target < 0) return null; // let go
                    if (h.Hits[2] > 0) return Reject.BeamDamaged;
                    if (ho.Target >= _u.Count) return Reject.TargetUnknown;
                    var ht = _u[ho.Target];
                    if (ht.S == s) return Reject.TargetFriendly;
                    if (!ht.OnField || (!_seen[s][ht.Id] && !_markers[s].ContainsKey(ht.Id))) return Reject.TargetUnknown;
                    if (ht.C.IsSquadron) return Reject.TargetSquadron;
                    if (ht.C.HullMilli >= h.C.HullMilli) return Reject.TargetNotSmaller;
                    return null;
                }
            case MoveOrder mo:
                if (mo.Waypoints.Count == 0) return Reject.OffField;
                foreach (var w in mo.Waypoints)
                {
                    if (!_field.In(w)) return Reject.OffField;
                    if (_knownDebris[s][_field.Idx(w)]) return Reject.KnownDebris;
                }
                if (mo.Facing < -1 || mo.Facing >= Dirs.Count) return Reject.BadFacing;
                foreach (int id in mo.Units) if (SpeedOf(_u[id]) <= _p.SpeedBase && SublightNow(_u[id]) <= 0) return Reject.CannotMove;
                foreach (int id in mo.Units) if (HeldNow(_u[id])) return Reject.Held; // rule: m7-battle-tactical §11 (Move), §15.2
                return null;
            case AttackOrder ao:
                if (ao.Target < 0 || ao.Target >= _u.Count) return Reject.TargetUnknown;
                var t = _u[ao.Target];
                if (t.S == s) return Reject.TargetFriendly;
                // a marker of a unit that left unseen stays a valid target: refusing it would tell the side it is gone (Dev lead on #581)
                if (!_seen[s][t.Id] && !_markers[s].ContainsKey(t.Id)) return Reject.TargetUnknown;
                foreach (int id in ao.Units) if (!_u[id].C.HasWeapon) return Reject.NoWeapon;
                return null;
            case RetreatOrder ro2:
                if (ro2.Edges != null)
                {
                    if (ro2.Edges.Count != ro2.Units.Count) return Reject.NotEdge;
                    foreach (var e in ro2.Edges) if (!_field.In(e) || !_field.IsEdge(e) || _knownDebris[s][_field.Idx(e)]) return Reject.NotEdge;
                }
                // squadrons leave only docked in a carrier (FightersJumpAlone off). rule: m7-battle-tactical §13.6
                foreach (int id in o.Units) if (_u[id].C.IsSquadron && !_p.FightersJumpAlone) return Reject.Squadron;
                foreach (int id in o.Units) if (!HyperdriveOk(_u[id])) return Reject.NoHyperdrive;
                return null;
            case PlaceOrder po:
                {
                    if (Phase != Phase.Deployment) return Reject.NotDeployment;
                    if (_setup.Owner is not Side ow || Si(ow) != s) return Reject.NotDefender;
                    if (po.Facing < 0 || po.Facing >= Dirs.Count) return Reject.BadFacing;
                    var u = _u[po.Unit];
                    if (u.C.IsSquadron) return Reject.Squadron;
                    var foot = Foot(u.C, po.Anchor, po.Facing);
                    if (foot.Any(x => !InZone(s, x, _zoneDepth[s]))) return Reject.OutsideZone;
                    if (foot.Any(x => !_field.Open(x) || (_occ[_field.Idx(x)] != 0 && _occ[_field.Idx(x)] != u.Id + 1))) return Reject.Overlaps;
                    return null;
                }
            default: return null;
        }
    }

    private void ClearOrder(U u)
    {
        u.Kind = OrderKind.None; u.Auto = false; u.Target = -1; u.Waypoints.Clear(); u.FinalFacing = -1; u.SpeedCap = 0;
        u.Path.Clear(); u.PathIdx = 0; u.HasPlanAim = false; u.HasClaim = false; u.Chase = false; u.LegPlanned = false; u.Wait = 0; u.BlockedNoted = false; u.WaitedForGoal = false;
        u.SelfDefence = false;
        u.JumpWait = 0; u.JumpNow = false;
        u.Countdown = -1; u.HasEdge = false; // a new order or Stop cancels a retreat and its countdown (Admiral Q15)
        u.Engage = -1; u.DockLeft = -1;
        if (u.C.IsSquadron) u.Dest = u.Stepping ? u.StepTo : u.Anchor;
    }

    /// <summary>
    /// Move: one unit goes through its waypoints; several form a group that moves at the slowest member's speed and keeps its shape (offsets from the
    /// member nearest the mean tile, not rotated). rule: m7-battle-tactical §7.7, §11 (Move)
    /// </summary>
    private void ApplyMove(int s, List<U> units, MoveOrder mo)
    {
        int facing = mo.Facing;
        int cap = units.Count > 1 ? units.Min(SpeedOf) : 0;
        Tile anchor = GroupAnchor(units);
        var taken = new HashSet<Tile>();
        foreach (var u in units)
        {
            var keep = mo.Append ? u.Waypoints.ToList() : new List<Tile>();
            ClearOrder(u);
            var wps = new List<Tile>(keep);
            foreach (var w in mo.Waypoints)
            {
                if (u.C.IsSquadron)
                {
                    // squadrons keep the group's shape but stack: room is needed only at the end of the move. rule: m7-battle-tactical §4.6, §13.3
                    var st = new Tile(w.X + u.Anchor.X - anchor.X, w.Y + u.Anchor.Y - anchor.Y);
                    if (!_field.In(st) || _knownDebris[s][_field.Idx(st)]) st = NearestFreeTile(s, st, new HashSet<Tile>());
                    wps.Add(st);
                    continue;
                }
                var t = GroupTile(s, u, anchor, w, units.Count > 1, taken);
                if (w == mo.Waypoints[^1]) taken.Add(t);
                wps.Add(t);
            }
            if (u.C.IsSquadron && wps.Count > 0) { wps[^1] = RoomTile(u, wps[^1]); u.Dest = wps[^1]; } // the overflow, in id order (4.6)
            u.Kind = OrderKind.Move; u.Waypoints = wps; u.SpeedCap = cap;
            if (facing >= 0 && !u.C.IsSquadron)
            {
                if (u.C.Maneuver <= 0) Emit(new CannotTurn(Tick, u.Id), MaskOf(s)); // rule: m7-battle-tactical §11 (Admiral change 4)
                else u.FinalFacing = facing;
            }
        }
    }

    /// <summary>The group's anchor: the member nearest the mean tile (compared in units x n to stay integer), ties lowest id. rule: m7-battle-tactical §7.7</summary>
    private static Tile GroupAnchor(List<U> units)
    {
        if (units.Count == 1) return units[0].Anchor;
        long mx = 0, my = 0;
        foreach (var u in units) { mx += u.Anchor.X; my += u.Anchor.Y; }
        long n = units.Count;
        // true squared distance on hexes: dq² + dq dr + dr²
        return units.OrderBy(u => { long a = u.Anchor.X * n - mx, b = u.Anchor.Y * n - my; return a * a + a * b + b * b; }).ThenBy(u => u.Id).First().Anchor;
    }

    /// <summary>A member's tile for a group waypoint: its offset from the anchor, or the nearest free tile when that is blocked or taken. rule: m7-battle-tactical §7.7</summary>
    private Tile GroupTile(int s, U u, Tile anchor, Tile w, bool group, HashSet<Tile> taken)
    {
        var t = new Tile(w.X + u.Anchor.X - anchor.X, w.Y + u.Anchor.Y - anchor.Y);
        // only the debris the side knows: an unseen rock is found on the way (7.5), never by placement or by the preview (Admiral 2026-12-12: no leak)
        if (group && (!_field.In(t) || _knownDebris[s][_field.Idx(t)] || taken.Contains(t))) t = NearestFreeTile(s, t, taken);
        return t;
    }

    /// <summary>
    /// For the order ghosts on screen: where each unit of a Move to one tile would be sent if the order were applied now (the same placement as the
    /// order itself; units sorted by id, own units on the field only). Read-only. rule: m7-battle-tactical §7.7, §18.2
    /// </summary>
    public IReadOnlyList<(int Unit, Tile Tile)> PreviewMove(Side side, IReadOnlyList<int> unitIds, Tile dest)
    {
        int s = Si(side);
        var units = unitIds.Distinct().OrderBy(x => x).Where(x => x >= 0 && x < _u.Count).Select(x => _u[x]).Where(u => u.S == s && u.OnField).ToList();
        var list = new List<(int, Tile)>();
        if (units.Count == 0) return list;
        Tile anchor = GroupAnchor(units);
        var taken = new HashSet<Tile>();
        // squadrons as ApplyMove places them: the group's shape, stacked, then the room overflow in id order, each member's end counting for
        // the next (§4.6). That needs their move ends (Dest) set one by one as the order would: done here and put back before returning.
        var saved = units.Where(u => u.C.IsSquadron).Select(u => (u, u.Dest)).ToList();
        try
        {
            foreach (var u in units)
            {
                if (u.C.IsSquadron)
                {
                    var st = new Tile(dest.X + u.Anchor.X - anchor.X, dest.Y + u.Anchor.Y - anchor.Y);
                    if (!_field.In(st) || _knownDebris[s][_field.Idx(st)]) st = NearestFreeTile(s, st, new HashSet<Tile>());
                    u.Dest = u.Stepping ? u.StepTo : u.Anchor; // as ClearOrder leaves it
                    u.Dest = RoomTile(u, st);
                    list.Add((u.Id, u.Dest));
                    continue;
                }
                var t = GroupTile(s, u, anchor, dest, units.Count > 1, taken);
                taken.Add(t);
                list.Add((u.Id, t));
            }
        }
        finally { foreach (var (u, d) in saved) u.Dest = d; }
        return list;
    }

    private Tile NearestFreeTile(int s, Tile from, HashSet<Tile> taken)
    {
        Tile best = from; long bd = long.MaxValue;
        foreach (var t in _field.Tiles)
        {
            if (!_field.In(t) || _knownDebris[s][_field.Idx(t)] || taken.Contains(t)) continue;
            long d = Field.Dist2(t, from);
            if (d < bd) { bd = d; best = t; }
        }
        return best;
    }

    private static int IndexIn(IReadOnlyList<int> list, int id)
    {
        for (int i = 0; i < list.Count; i++) if (list[i] == id) return i;
        return -1;
    }

    private void StartRetreat(U u, Tile? edge = null)
    {
        if (!HyperdriveOk(u)) return;
        ClearOrder(u);
        u.Kind = OrderKind.Retreat;
        u.EdgeTries = 0;
        if (edge is Tile e) { u.Edge = e; u.HasEdge = true; } // rule: m7-battle-tactical §14.3 (an edge of the player's or admiral's choice)
        Emit(new RetreatStarted(Tick, u.Id), MaskOf(u.S));
        if (!u.Stepping && !AtExit(u)) PlanRetreat(u, false);
        // a retreating carrier recalls its own launched squadrons; they dock on it as it goes (Admiral on QA-152). rule: m7-battle-tactical §13.4, §14.3
        if (IsCarrier(u))
        {
            foreach (var q in _u)
                if (q.Carrier == u.Id && q.OnField && q.C.IsSquadron && q.Kind != OrderKind.Recall) { ClearOrder(q); q.Kind = OrderKind.Recall; PlanRecall(q); }
            // and, when no other carrier of the side is up with a free berth, the side's carrier-less squadrons it has berths for, lowest id
            // first: they would be stranded and lost the moment it jumps (QA-152 seed 204: four based Breakers beside a leaving Edict). rule: §13.6, §14.3
            bool other = false;
            foreach (var c in _u) if (c != u && c.S == u.S && CarrierUp(c) && FreeBerths(c) > 0) { other = true; break; }
            if (!other)
                foreach (var q in _u)
                {
                    if (FreeBerths(u) <= 0) break;
                    if (q.S != u.S || !q.C.IsSquadron || !q.OnField || (q.Carrier >= 0 && Takes(_u[q.Carrier]))) continue;
                    ClearOrder(q); q.Carrier = u.Id; q.HadCarrier = true; q.Kind = OrderKind.Recall; PlanRecall(q);
                }
            // and launches nothing more by itself: a launch under way stops, the automatic one never comes (an Edict that saw the enemy and
            // left at once put its wing out after the recall and jumped without it; T96d seed 257). A Launch order still launches. rule: §13.1, §14.3
            u.LaunchLeft = -1; u.AutoLaunched = true;
        }
    }

    /// <summary>Where a retreating ship may start its countdown: its chosen edge tile, else any edge tile (a chosen edge it cannot reach: any). rule: m7-battle-tactical §14.3</summary>
    private bool AtExit(U u) => _field.IsEdge(u.Anchor) && (!u.HasEdge || u.Anchor == u.Edge);

    private bool HyperdriveOk(U u) => u.C.Hyperdrive > 0 && u.Hits[4] < Math.Max(1, u.C.HyperdriveComponents);

    private bool CanHurtNow(U u, U t)
    {
        bool up = t.Shield > 0;
        foreach (var v in _m.PerBattery(u.C, t.C, up)) if (v > 0) return true;
        return false;
    }

    // ================================================================== the tick. rule: m7-battle-tactical §Tick order

    /// <summary>One tick (100 ms). Does nothing during deployment or after the end.</summary>
    public void Step()
    {
        if (Phase != Phase.Running) return;
        // 1 orders
        if (_pending.Count > 0)
        {
            var batch = _pending.ToList(); _pending.Clear();
            foreach (var (seq, s, o) in batch) Apply(seq, s, o);
        }
        bool beat = Tick % _p.BeatTicks == 0;
        // 2 specials: interdiction fields, Hold beams and pulls
        SpecialsTick();
        // 3 launch and dock
        FighterTick(beat);
        // planning for orders and behaviour on beats (before movement, so a new plan moves this tick)
        if (beat) PlanBeat();
        // 4 movement (turn order: neither side first by id)
        foreach (var u in TurnOrder()) if (u.OnField) MoveTick(u);
        // 5 sight
        UpdateSight();
        BreakOffSight();
        CoverSight();
        // 6 combat beat
        if (beat) CombatBeat(Tick / _p.BeatTicks);
        // 7 retreat
        RetreatTick();
        // 8 closing field
        ClosingTick();
        // 10 end
        EndCheck();
        // 12 admirals
        if (beat && Phase == Phase.Running)
            for (int k = 0; k < 2; k++) // the leading side first (AlternateSideOrder), else the Collective first
            {
                int s = _p.AlternateSideOrder ? (Lead() + k) & 1 : Coll - k;
                if (_admiral[s] != null) _admiral[s]!.Think(View(SideOf(s)), new Sink(this, SideOf(s)));
            }
        Tick++;
    }

    /// <summary>
    /// A break-off is told to the enemy at the first tick it sees one of the breaking side's ships under a retreat order (then or later), never
    /// while it sees none: the notice must not tell what sight does not (Admiral on #585). rule: m7-battle-tactical §16.4.8
    /// </summary>
    private void BreakOffSight()
    {
        // (the notice names the hit as the order gave it; the enemy knows its own ship)
        for (int s = 0; s < 2; s++)
        {
            if (!_brokeOff[s] || _breakSeen[s]) continue;
            int o = 1 - s;
            foreach (var u in _u)
                if (u.S == s && u.OnField && !u.C.IsSquadron && u.Kind == OrderKind.Retreat && _seen[o][u.Id])
                {
                    _breakSeen[s] = true;
                    Emit(Notice(s, o), 1 << o);
                    break;
                }
        }
    }

    /// <summary>The enemy is told a ship covers the withdrawal the first time it sees it covering. rule: m7-battle-tactical §16.4.11</summary>
    private void CoverSight()
    {
        foreach (var u in _u)
        {
            if (!u.Covering || u.CoverSeen || !u.OnField || !_seen[1 - u.S][u.Id]) continue;
            u.CoverSeen = true;
            Emit(new CoveringWithdrawal(Tick, u.Id), 1 << (1 - u.S));
        }
    }

    /// <summary>The side that goes first this tick: (tick + tick / BeatTicks) mod 2, so it changes every tick and also from one beat tick to the next
    /// (plain tick mod 2 would give the same side every beat, since beats fall on even ticks). rule: m7-battle-tactical §Tick order</summary>
    private int Lead() => (Tick + Tick / _p.BeatTicks) & 1;

    private readonly List<U>?[] _turn = new List<U>?[2];
    private int _turnUnits = -1;

    /// <summary>Units in turn order: with AlternateSideOrder, one unit of each side in id order, the leading side first; else id order
    /// (the Collective first). Planning and movement walk this, so neither side claims or takes a tile first by id. rule: m7-battle-tactical §Tick order</summary>
    private IReadOnlyList<U> TurnOrder()
    {
        if (!_p.AlternateSideOrder) return _u;
        if (_turnUnits != _u.Count)
        {
            _turnUnits = _u.Count;
            for (int lead = 0; lead < 2; lead++)
            {
                var a = _u.Where(x => x.S == lead).ToList();
                var b = _u.Where(x => x.S != lead).ToList();
                var l = new List<U>(_u.Count);
                for (int i = 0; i < Math.Max(a.Count, b.Count); i++)
                {
                    if (i < a.Count) l.Add(a[i]);
                    if (i < b.Count) l.Add(b[i]);
                }
                _turn[lead] = l;
            }
        }
        return _turn[Lead()]!;
    }

    /// <summary>An admiral's queries: its own generator (battle seed and side, its own stream), path and preview queries on its side's
    /// knowledge only. rule: m7-battle-tactical §16.1</summary>
    private sealed class Ctx : IAdmiralContext
    {
        private readonly TacticalBattle _b; private readonly int _s;
        public Ctx(TacticalBattle b, int s) { _b = b; _s = s; Rng = new GameRng(b._setup.BattleSeed ^ 0x9E3779B97F4A7C15UL, 101UL + (ulong)s); }
        public Side Side => SideOf(_s);
        public GameRng Rng { get; }
        public bool In(Tile t) => _b._field.In(t);
        public bool IsEdge(Tile t) => _b._field.IsEdge(t);
        public bool OwnDestroyed(int unit) => unit >= 0 && unit < _b._u.Count && _b._u[unit].S == _s && _b._u[unit].End == UnitEnd.Destroyed;
        private U? Own(int id) => id >= 0 && id < _b._u.Count && _b._u[id].S == _s && _b._u[id].OnField ? _b._u[id] : null;
        public int PathTicks(int unit, Tile tile)
        {
            var u = Own(unit);
            if (u == null || !_b._field.In(tile)) return -1;
            if (u.Anchor == tile) return 0;
            var p = _b.FindPath(u, t => t == tile, tile, false);
            if (p == null) return -1;
            int sp = Math.Max(1, _b.SpeedOf(u));
            return (int)((_b.PathCost(u, p) + sp - 1) / sp);
        }
        public Tile? NearestEdge(int unit, Func<Tile, bool> allowed)
        {
            var u = Own(unit);
            if (u == null) return null;
            if (_b._field.IsEdge(u.Anchor) && allowed(u.Anchor)) return u.Anchor;
            var p = _b.FindPath(u, t => _b._field.IsEdge(t) && allowed(t), null, false);
            return p is { Count: > 0 } ? p[^1] : null;
        }
        public IReadOnlyList<(int Unit, Tile Tile)> PreviewMove(IReadOnlyList<int> unitIds, Tile dest) => _b.PreviewMove(Side, unitIds, dest);
        public ReachPreview PreviewReach(int unitId, Tile anchor, int facing) => Own(unitId) == null ? new ReachPreview(Array.Empty<IReadOnlyList<Tile>>(), Array.Empty<int>()) : _b.PreviewReach(unitId, anchor, facing);
        // today the attacker knows no debris at deployment (§6.6); the home-ground rule will change this. rule: m7-battle-tactical §6.6
        public bool AttackerKnowsAtDeployment(Tile t) => false;
        public int TicksUntilClosed(Tile t) => _b.TicksUntilClosed(_s, t);
        public bool KnownClear(Tile a, Tile b) => _b._field.In(a) && _b._field.In(b) && _b._field.ClearBy(a, b, t => _b._knownDebris[_s][_b._field.Idx(t)]);
    }

    /// <summary>For side s: ticks until the tile's row closes, from the countdowns s is told only (0 closed, -1 not due or not told); the k-th
    /// row after the next closes ClosingStepTicks after the one before. rule: m7-battle-tactical §16.4.10 (QA-154)</summary>
    private int TicksUntilClosed(int s, Tile t)
    {
        if (!_field.In(t)) return -1;
        if (Closed(t)) return 0;
        int best = -1, R = _field.Radius;
        for (int h = 0; h < 2; h++)
        {
            if (!_attacker[h] || !CloseSeen(s, h)) continue;
            int left = TicksToClose(h);
            if (left < 0) continue;
            for (int k = _closed[h] + 1; k <= R; k++)
            {
                if (!InZoneRows(t, R, k, _north[h])) continue;
                int at = left + (k - _closed[h] - 1) * _p.ClosingStepTicks;
                if (best < 0 || at < best) best = at;
                break;
            }
        }
        return best;
    }

    private sealed class Sink : IOrderSink
    {
        private readonly TacticalBattle _b; private readonly Side _s;
        public Sink(TacticalBattle b, Side s) { _b = b; _s = s; }
        public void Submit(TacticalOrder order) => _b.Submit(_s, order);
    }

    /// <summary>Runs until the end (or the cap). For headless runs.</summary>
    public TacticalResult Run()
    {
        Begin();
        while (Phase == Phase.Running) Step();
        return Result!;
    }

    /// <summary>Side <paramref name="s"/> has hit something: one of its units dealt shield or hull damage. A refusal by such a side is
    /// FiredAndLeft, never Refused (Admiral 2026-12-13). rule: m7-battle-tactical §16.5.8</summary>
    private bool HasHit(int s) => _u.Any(x => x.S == s && x.DealtShield + x.DealtHull > 0);

    /// <summary>The break-off notice of side <paramref name="s"/> as told to side <paramref name="to"/>: the reason and the enemy capital ship it
    /// names. The breaking side is told "destroyed" only if it saw it die; the other side knows its own ship. The other side hears only the
    /// reasons it can see for itself (after a hit, a refusal); Beaten and Late reach it as None during play (Ponytail on #609: no intel), the
    /// true reason at the end (Admiral on #610). rule: m7-battle-tactical §16.5.8, §17.4</summary>
    private BreakingOff Notice(int s, int to, bool atEnd = false)
    {
        int h = _breakHit[s];
        bool dead = h >= 0 && (to == s ? _breakHitDead[s] : !_u[h].OnField && _u[h].End == UnitEnd.Destroyed);
        var why = _breakReason[s];
        if (to != s && !atEnd && why is BreakOffReason.Beaten or BreakOffReason.Late) why = BreakOffReason.None; // at the end the whole truth
        return new BreakingOff(Tick, SideOf(s), why, h, h >= 0 ? _u[h].C.Name : null, dead);
    }
}
