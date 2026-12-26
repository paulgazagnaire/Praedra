using System.Collections.Immutable;
using Praedra.Core.Clock;

namespace Praedra.Core.SpaceBattle;

/// <summary>All that burning engines say of the ship they push. rule: m7-space-battle §24.2</summary>
public enum ContactSize { Small, Medium, Large }

/// <summary>
/// Burning engines that a side sees from further off than it could see the ship. The place in millimetres is wrong by up to <see cref="SpaceParams.ContactBlurM"/>; which ship it is, nobody
/// knows. The number stays the same while it lasts, and no other contact of this side ever gets it. rule: m7-space-battle §24.2
/// </summary>
public sealed record Contact(int Number, long X, long Y, ContactSize Size, int Since)
{
    /// <summary>How it moves, micrometres a tick, as <see cref="Motion"/> has it.</summary>
    public long VX { get; init; }
    public long VY { get; init; }
    /// <summary>The last tick in which its engines were seen to burn; since then it is only taken to glide on. rule: m7-space-battle §24.3</summary>
    public int Heard { get; init; }
}

/// <summary>
/// From how far off this ship shows itself to the best eyes the enemy brought, with no rock and no gas in between: metres from middle to middle in which it is seen, and metres in which its engines
/// show it as a contact, 0 while they are dark. Quiet: it is Passive and its engines are dark. rule: m7-space-battle §24.1, §24.5
/// </summary>
public sealed record Showing(int SeenM, int ContactM, bool Quiet);

// Contacts: ships that are seen by their engines, and ships that keep quiet. rule: m7-space-battle §24
public sealed partial class SpaceBattle
{
    // the numbers of this file that are not in data/design/space-battle.csv. rule: m7-space-battle §24
    private const ulong ContactStream = 24;                 // where a contact is drawn comes from a stream of the battle's generator of its own: the shells draw as if there were no contacts
    private const int ListenTicks = 5;                      // each ship is looked for twice a second
    private const int BlurFromM = 100;                      // a contact is wrong by this much at least
    private const int MediumMm = 350_000, LargeMm = 800_000; // from this length on
    private const long FollowMm = 400_000;                  // a ship on its way to a contact lays out its way anew when that one has moved so far

    private struct Trace { public int Number, Since, Heard; public bool On, First; public long OffX, OffY; public Motion M; }
    private readonly Trace[][] _traces = { Array.Empty<Trace>(), Array.Empty<Trace>() }; // by side, and by the ship it is; what comes of a contact, only an order to go there tells the battle
    private readonly int[] _contacts = new int[2];          // by side: the last number given
    private GameRng? _blur;

    private static bool Burns(SpaceShip s) => !s.Gone && s.Thrust != Thrust.None;
    private static bool IsQuiet(SpaceShip s) => s.Squadron == null && s.Behaviour == SpaceBehaviour.Passive && !Burns(s); // a squadron is never still

    /// <summary>How well somebody with these eyes would see this ship. rule: m7-space-battle §21.3, §24.5</summary>
    private Eye ToSee(SpaceShip x, in Eye eye)
    {
        long range = eye.RangeMm;
        if (x.FieldTicks > 0) range = range * Data.Params.FieldSightPercent / 100;
        if (IsQuiet(x)) range = range * Data.Params.QuietPercent / 100;
        return eye with { RangeMm = (int)range };
    }

    private Eye ToHear(SpaceShip x, in Eye eye) { var e = ToSee(x, eye); return e with { RangeMm = (int)((long)e.RangeMm * Data.Params.ContactPercent / 100) }; }

    /// <summary>What this side makes out of the engines that burn beyond its sight. rule: m7-space-battle §24.1 to §24.3, §Tick order 4</summary>
    private void Listen(int side, Eye[] eyes)
    {
        if (_traces[side].Length == 0) _traces[side] = new Trace[_ships.Length];
        foreach (var x in _ships)
        {
            if (x.Side == side) continue;
            ref var t = ref _traces[side][x.Id];
            bool seen = Seen(side, x);
            if (!seen && (Tick + x.Id) % ListenTicks == 0 && Burns(x) && Hears(side, x, eyes))
            {
                if (!t.On)
                {
                    _blur ??= new GameRng(Seed, ContactStream);
                    int way = _blur.NextInt(0, SpaceMath.Turn - 1);
                    long off = _blur.NextInt(BlurFromM, Data.Params.ContactBlurM) * 1000L;
                    t = new Trace { On = true, First = t.Number == 0, Number = ++_contacts[side], Since = Tick, OffX = SpaceMath.Scale(off, SpaceMath.Sin(way)), OffY = SpaceMath.Scale(off, SpaceMath.Cos(way)) };
                    Tell(new ContactChanged(Tick, side, t.Number, true, -1), Bit(side) | TruthOnly);
                }
                t.M = x.M; t.Heard = Tick;
                continue;
            }
            if (!t.On) continue;
            t.M.X += t.M.VX; t.M.Y += t.M.VY;
            if (!seen && Tick - t.Heard <= Data.Params.ContactStaysTicks) continue;
            t.On = false;
            Tell(new ContactChanged(Tick, side, t.Number, false, seen ? x.Id : -1), Bit(side) | TruthOnly);
        }
    }

    private bool Hears(int side, SpaceShip x, Eye[] eyes)
    {
        foreach (var s in _ships)
        {
            if (s.Gone || s.Side != side) continue;
            var eye = ToHear(x, eyes[s.Id]);
            if (SpaceMath.Length(x.M.Xmm - eye.X, x.M.Ymm - eye.Y) <= eye.RangeMm && Sight.Sees(eye, x.M.Xmm, x.M.Ymm)) return true;
        }
        return false;
    }

    internal static ContactSize SizeOf(SpaceClass c) => c.LengthMm >= LargeMm ? ContactSize.Large : c.LengthMm >= MediumMm ? ContactSize.Medium : ContactSize.Small;

    private ImmutableArray<Contact> ContactsOf(int side) => _traces[side].Select((t, i) => (t, i)).Where(x => x.t.On).OrderBy(x => x.t.Number)
        .Select(x => new Contact(x.t.Number, x.t.M.Xmm + x.t.OffX, x.t.M.Ymm + x.t.OffY, SizeOf(_ships[x.i].Class), x.t.Since) { VX = x.t.M.VX, VY = x.t.M.VY, Heard = x.t.Heard }).ToImmutableArray();

    /// <summary>rule: m7-space-battle §24.5</summary>
    private Showing ShowingOf(SpaceShip s, bool quiet, bool burns)
    {
        if (_allSeen) return new Showing((int)(2 * Scene.RadiusMm / 1000), 0, quiet); // wherever it is. rule: m7-space-battle §27.4
        long eyes = _ships.Where(x => x.Side != s.Side).Select(x => (long)x.Class.SightMm).DefaultIfEmpty(0).Max(); // everybody saw at the start who came. rule: m7-space-battle §13.6
        if (s.FieldTicks > 0) eyes = eyes * Data.Params.FieldSightPercent / 100;
        return new Showing((int)(eyes * (quiet ? Data.Params.QuietPercent : 100) / 100 / 1000), burns ? (int)(eyes * Data.Params.ContactPercent / 100 / 1000) : 0, quiet);
    }

    // ---- an order to go and look. rule: m7-space-battle §24.4

    private int IndexOf(int side, int contact) => contact <= 0 ? -1 : Array.FindIndex(_traces[side], t => t.Number == contact);

    /// <summary>The order with the place where the contact is now; as it is when nobody knows of it any more.</summary>
    private SpaceOrder ToContact(SpaceOrder o)
    {
        if (o.Contact <= 0 || o.Ship < 0 || o.Ship >= _units.Length) return o;
        var s = _units[o.Ship];
        if (IndexOf(s.Side, o.Contact) is not (>= 0 and var i) || !_traces[s.Side][i].On) return o;
        var t = _traces[s.Side][i];
        return o with { Points = ImmutableArray.Create((t.M.Xmm + t.OffX, t.M.Ymm + t.OffY)) };
    }

    /// <summary>The contact is still about where this order leads.</summary>
    private static bool SameGoal(SpaceOrder? now, SpaceOrder o) => o.Contact <= 0 || now is { Points: { IsDefaultOrEmpty: false } p } && SpaceMath.Length(p[^1].X - o.Points[^1].X, p[^1].Y - o.Points[^1].Y) <= FollowMm;

    /// <summary>It goes after its contact. Once that is a ship, it attacks it; Passive, or when its guns can do nothing to it, it does not. rule: m7-space-battle §24.4</summary>
    private void Follow(SpaceShip s)
    {
        var o = s.Order!;
        int i = IndexOf(s.Side, o.Contact);
        if (o.HuntsOn && !HuntGoesOn(s, o, i) || i < 0) return;
        if (Seen(s.Side, _ships[i]))
        {
            if (s.Behaviour == SpaceBehaviour.Passive) { s.Order = o with { Contact = 0 }; return; }
            if (CanHurt(s, _ships[i])) { Take(s, AsBefore(s, i), true); s.Meant = i; } else EndOrder(s, "found");
            s.FightsOn = Data.Params.FightsOn;
            return;
        }
        if (!_traces[s.Side][i].On) return; // it goes to where it was last
        var order = OnField(o);
        if (SameGoal(o, order)) return;
        Begins(s, order);
        MakePlan(s, PlanReason.Target);
    }
}
