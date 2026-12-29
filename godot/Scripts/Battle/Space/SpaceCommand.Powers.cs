using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// What only some ships can do, and how a ship goes about its attack (70-the-battle-screen, B4): the field that lets nobody leave, the Hold beam, lying quiet, and close in, from afar or from behind.
// The rules decide what comes of it (sheet m7-space-battle §21 to §24); the numbers in the line over the bar are those of their preview.
public partial class SpaceCommand
{
    bool _holds; // the next click says whom the Hold beam takes; the one it has already it keeps until then
    readonly Dictionary<int, (Rules.AttackManner How, float Till)> _manner = new(); const float MannerWaits = 5; // by ship: how the next click makes it attack, chosen and not used yet; a choice that has already changed the attack under way waits so many seconds of the battle for a click on another one
    readonly Dictionary<int, (Rules.FieldSwitch Now, int Tick)> _switched = new(); // set in this tick, not in the battle's view yet

    // ---------------------------------------------------------------- how it attacks

    /// <summary>How it attacks now, or will with the next click: what the button shows.</summary>
    Rules.AttackManner MannerOf(int ship) => Chosen1(ship) ?? AttacksNow(ship) ?? (OrderOf(ship) is { Until: >= 0 } covers ? covers.Manner : Rules.AttackManner.Close); Rules.AttackManner? Chosen1(int ship) => _manner.TryGetValue(ship, out var m) && _clock <= m.Till ? m.How : null; Rules.AttackManner? AttacksNow(int ship) => OrderOf(ship) is { Kind: Rules.SpaceOrderKind.Attack, Manner: not Rules.AttackManner.Hold } o ? o.Manner : null;
    /// <summary>How a click on that enemy makes it attack. "From behind" is for one attack: chosen once it stayed for the whole battle, and a plain click three enemies later was no plain attack (the Admiral, 28 December, order 223). A second click on whom it attacks already changes nothing.</summary>
    Rules.AttackManner ClickManner(int ship, int on) => Chosen1(ship) ?? (on >= 0 && GoesAt(ship, on) && OrderOf(ship) is { Manner: not Rules.AttackManner.Hold } o ? o.Manner : Rules.AttackManner.Close);
    Can AttackButton(Rules.ShipView[] ships)
    {
        var m = MannerOf(ships[0].Id); return new("Attack", Key.N, m switch { Rules.AttackManner.KeepAway => SpaceIcons.Afar, Rules.AttackManner.FromBehind => SpaceIcons.Behind, _ => SpaceIcons.Close }, On: m != Rules.AttackManner.Close, Not: ships.All(s => s.Class.Batteries.IsDefaultOrEmpty));
    }
    /// <summary>What comes after this one. For small ships alone "from behind" comes first: with CIWS they do no harm to a big hull but to the engines, the pointer says so with this key beside it, and the first press gave "from afar" (the Admiral, 27 December, 16:03).</summary>
    Rules.AttackManner AfterThat(Rules.AttackManner m) => _chosen.All(i => _view.Ship(i) is not { Class.Small: false })
        ? m switch { Rules.AttackManner.Close => Rules.AttackManner.FromBehind, Rules.AttackManner.FromBehind => Rules.AttackManner.KeepAway, _ => Rules.AttackManner.Close }
        : m switch { Rules.AttackManner.Close => Rules.AttackManner.KeepAway, Rules.AttackManner.KeepAway => Rules.AttackManner.FromBehind, _ => Rules.AttackManner.Close };
    /// <summary>Close in, from afar, from behind, and round again: for what the ships attack now, or for the next click when they attack nobody.</summary>
    void NextManner()
    {
        if (_chosen.Count == 0) { Refuse("Choose a ship first", Pointer); return; } var next = AfterThat(MannerOf(_chosen[0]));
        var now = _chosen.Where(i => OrderOf(i) is { Kind: Rules.SpaceOrderKind.Attack, Manner: not Rules.AttackManner.Hold } o && o.Manner != next && _view.Ship(o.Target) != null).Select(i => Rules.SpaceOrder.Attack(i, OrderOf(i).Target, next)).ToArray(); if (now.Length > 0) Give(now);
        foreach (int i in _chosen) _manner[i] = (next, AttacksNow(i) == null ? float.MaxValue : _clock + MannerWaits);
    }

    // ---------------------------------------------------------------- quiet

    /// <summary>It holds its fire and has nowhere to go: its engines are dark as soon as it stands.</summary>
    bool Hushed(Rules.ShipView s) => BehaviourOf(s) == Rules.SpaceBehaviour.Passive && OrderOf(s.Id) == null;
    Can QuietButton(Rules.ShipView[] ships) => new("Quiet", Key.C, SpaceIcons.Quiet, On: ships.All(Hushed));
    void Hush()
    {
        if (_chosen.Count == 0) { Refuse("Choose a ship first", Pointer); return; } if (_chosen.All(i => Hushed(_view.Ship(i)))) Give(_chosen.Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Defensive)).ToArray());
        else Give([.. _chosen.Where(i => OrderOf(i) != null).Select(Rules.SpaceOrder.Stop), .. _chosen.Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Passive))]);
    }

    // ---------------------------------------------------------------- what only some can

    static bool ShotOut(Rules.ShipView s) => s.Systems[(int)Rules.SpaceSystem.HoldBeam] >= Rules.SpaceDamage.Broken;
    IEnumerable<Can> Powers(Rules.ShipView[] ships)
    {
        var field = ships.Where(s => s.Class.HasField).ToArray(); if (field.Length > 0) { int power = field.Max(s => s.Field?.Power ?? 0); yield return new("Field", Key.F, SpaceIcons.Field, On: field.Any(s => SwitchOf(s) switch { Rules.FieldSwitch.On => true, Rules.FieldSwitch.Off => false /* told so while the battle stands: it still runs, but not for long */, _ => s.Field is { Power: > 0 } }), Not: field.All(ShotOut), Works: power is > 0 and < Rules.SpaceBattle.FullPower ? power / (float)Rules.SpaceBattle.FullPower : -1, Own: true); }
        var beam = ships.Where(s => s.Class.HasBeam).ToArray(); if (beam.Length > 0) { int power = beam.Max(s => s.Beam?.Power ?? 0); yield return new("Hold beam", Key.H, SpaceIcons.HoldBeam, On: _holds || beam.All(s => HoldsBy(s.Id) >= 0), Not: beam.All(ShotOut), Works: power is > 0 and < Rules.SpaceBattle.FullPower ? power / (float)Rules.SpaceBattle.FullPower : -1, Own: true); }
    }

    Rules.FieldSwitch SwitchOf(Rules.ShipView s) => _switched.TryGetValue(s.Id, out var b) ? b.Now : s.Field?.Switch ?? Rules.FieldSwitch.Self;
    static Rules.FieldSwitch After(Rules.FieldSwitch now) => now switch { Rules.FieldSwitch.Self => Rules.FieldSwitch.On, Rules.FieldSwitch.On => Rules.FieldSwitch.Off, _ => Rules.FieldSwitch.Self };
    Rules.SpaceOrder[] FieldOrders() { var with = _chosen.Select(i => _view.Ship(i)).Where(s => s is { Class.HasField: true }).ToArray(); return with.Length == 0 ? [] : with.Select(s => Rules.SpaceOrder.Field(s.Id, After(SwitchOf(with[0])))).ToArray(); }
    void SwitchField() { var orders = FieldOrders(); if (orders.Length > 0) Give(orders); else Refuse(_chosen.Count == 0 ? "Choose a ship first" : Why("nofield"), Pointer); }

    /// <summary>Whom this ship has been told to hold, or -1.</summary>
    int HoldsBy(int ship) => OrderOf(ship) is { Kind: Rules.SpaceOrderKind.Attack, Manner: Rules.AttackManner.Hold } o ? o.Target : -1;
    Rules.SpaceOrder[] HoldOrders(int on) => _chosen.Where(i => _view.Ship(i) is { Class.HasBeam: true }).Select(i => Rules.SpaceOrder.Hold(i, on)).ToArray();
    /// <summary>The one it attacks already is the one the button means.</summary>
    int HoldTarget() => _chosen.Where(i => _view.Ship(i) is { Class.HasBeam: true }).Select(i => OrderOf(i) is { Kind: Rules.SpaceOrderKind.Attack } o && _view.Ship(o.Target) != null ? o.Target : -1).DefaultIfEmpty(-1).First();
    void Holds1()
    {
        var with = _chosen.Where(i => _view.Ship(i) is { Class.HasBeam: true }).ToArray(); if (with.Length == 0) { _holds = false; Refuse(_chosen.Count == 0 ? "Choose a ship first" : Why("nobeam"), Pointer); return; } _backing = _turns = _strikes = false;
        bool all = with.All(i => HoldsBy(i) >= 0); if (_holds) { _holds = false; if (all) Give(with.Select(i => Rules.SpaceOrder.Attack(i, HoldsBy(i), MannerOf(i))).ToArray()); return; } // a second time: it lets go and goes on fighting
        if (!all && HoldTarget() is >= 0 and int on && HoldWay(on)?.Why == null) Give(HoldOrders(on)); else _holds = true;
    }
    void TakeHold(int on, Vector2 at) { if (on < 0 || Mine(on)) Refuse("Click the ship that is to stay", at); else Give(HoldOrders(on)); }
    SpaceHost.Way HoldWay(int on) => _shown?.Ways.FirstOrDefault(w => w.Order.Manner == Rules.AttackManner.Hold && w.Order.Target == on);

    /// <summary>The pointer is on a button whose doing the rules can tell beforehand: what it would order.</summary>
    Rules.SpaceOrder[] OnPower()
    {
        if (!_ready || Over || !_overPanel || _orderBar.At(Pointer) is not { } b) return null; return b.Name switch { "Quiet" => _chosen.Select(i => Rules.SpaceOrder.Behave(i, Rules.SpaceBehaviour.Passive)).ToArray(), "Field" => FieldOrders(), "Hold beam" when HoldTarget() is >= 0 and int on => HoldOrders(on), _ => null };
    }

    // ---------------------------------------------------------------- in words

    static string Km(int metres) => (metres / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
    public string PowerWords(string name, Rules.ShipView s)
    {
        switch (name)
        {
            case "Attack": return MannerOf(s.Id) switch { Rules.AttackManner.KeepAway => "Attack from afar. It stays at the end of its reach, but backs off at half speed.", Rules.AttackManner.FromBehind => "Attack from behind, for the engines. It is out of reach on the way round to the stern.", _ => "Attack close in. It goes where its guns hit best." } + $" Click: {AfterThat(MannerOf(s.Id)) switch { Rules.AttackManner.KeepAway => "from afar", Rules.AttackManner.FromBehind => "from behind", _ => "close in" }}.";
            case "Quiet":
                if (_chosen.All(i => Hushed(_view.Ship(i)))) return (s.StaysQuiet ? "Quiet under fire. It shoots only when you order an attack" : "Quiet. It holds its fire until it is hit or you order an attack") + (s.Showing is { Quiet: true } dark ? $"; seen from {Km(dark.SeenM)} km" : "") + ". Click: Defensive.";
                return "Quiet. It stops and holds its fire until it is hit or you order an attack" + (_shown?.Ways.FirstOrDefault(w => w.Showing != null)?.Showing is { } will && s.Showing is { } is1 && will.SeenM < is1.SeenM ? $"; seen from {Km(will.SeenM)} km, not {Km(is1.SeenM)}." : ".");
            case "Field":
                var f = _chosen.Select(i => _view.Ship(i)).First(q => q.Class.HasField); if (ShotOut(f)) return "Field. Its generator is shot out."; bool runs = f.Field is { Power: > 0 }; var way = _shown?.Ways.FirstOrDefault(w => w.Field != null)?.Field; return SwitchOf(f) switch
                {
                    Rules.FieldSwitch.On => $"Field on. No enemy can jump out;{NobodyIn(false)} the ship is seen from {Times(way?.SeenPercent ?? _view.Data.Params.FieldSightPercent)} as far. Click: off.", Rules.FieldSwitch.Off => "Field off. They can leave. Click: by itself.",
                    _ => runs ? $"Field on, by itself. No enemy can jump out.{NobodyIn(true)} Click: keep it on." : $"Field, by itself {(Duty != null && DutyIs == Rules.SpaceTaskKind.Escort && !OnGuard ? $"as soon as {Them} can jump" : "when it sees an enemy leave")}. Click: on now{(way is { HoldsAt: >= 0 } ? $", it holds in {Math.Max(1, (way.HoldsAt - _view.Tick + 9) / 10)} s" : "")}.{(_view.Reserve.IsDefaultOrEmpty ? "" : NobodyIn(true))}",
                };
            case "Hold beam": return "Hold. " + HoldWords(_chosen.Select(i => _view.Ship(i)).First(q => q.Class.HasBeam));
        }
        return name + ".";
    }
    /// <summary>What the field of a ship does, for its line in the list; null: it has none, or it waits until an enemy leaves.</summary>
    string FieldDoes(int ship) => _view.Ship(ship) is not { Class.HasField: true } s || s.Side != Side || LetsGo(s) != null /* that says more */ ? null : ShotOut(s) ? "Field shot out" : SwitchOf(s) switch { Rules.FieldSwitch.On => "Field on", Rules.FieldSwitch.Off => "Field off", _ => s.Field is { Power: > 0 } ? "Field on" : null };
    /// <summary>Only the campaign has ships that wait in the Deep; anywhere else the words would be about nothing. rule: m7-space-battle §21.6, §32</summary>
    string NobodyIn(bool alone) => _view.Scene.MostSquadrons == 0 ? "" : alone ? " Nobody comes in while the field is on." : " nobody comes in, friend or enemy;";
    static string Times(int percent) => percent == 150 ? "half again" : percent == 200 ? "twice" : (percent / 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " times";

    string HoldWords(Rules.ShipView s)
    {
        if (ShotOut(s)) return "Its beam is shot out."; int on = HoldsBy(s.Id); if (on >= 0 && _view.Ship(on) is { } his) return _holds ? $"Click another ship. Once more here: it lets the {his.Class.Name} go." : Grips(s, on) ? $"The {his.Class.Name} cannot fly or jump.{OutOfReach(s, his)} Click: another ship, or let it go." : Reaches(s, on) ? $"The beam takes hold of the {his.Class.Name}." : Blocked(s, his, Shuts(s, his)) ?? $"It goes for the {his.Class.Name}.";
        on = HoldTarget(); if (on < 0 || _holds || _view.Ship(on) is not { } foe) return $"Then click the ship that is to stay. It reaches {Km(_view.Data.Params.BeamReachM)} km."; var way = HoldWay(on); if (way?.Why != null) return $"The {foe.Class.Name}: {char.ToLowerInvariant(Why(way.Why)[0])}{Why(way.Why)[1..]}.";
        return way?.Holds is not { } h ? $"The {foe.Class.Name} cannot fly or jump any more." : h.HeldAt >= 0 ? $"The {foe.Class.Name} cannot fly or jump any more, in {Math.Max(1, (h.HeldAt - _view.Tick + 9) / 10)} s.{OutOfReach(s, foe)}" : Blocked(s, foe, h.Why) ?? $"It goes for the {foe.Class.Name}.";
    }
    /// <summary>The beam keeps it where its own guns do not reach the ship that holds it. rule: m7-space-battle §22.3</summary>
    string OutOfReach(Rules.ShipView s, Rules.ShipView foe) => !foe.Leaving && Rules.SpaceBattle.Arm(s.Class, foe.Class, _view.Data.Params) > 0 ? $" Its guns do not reach the {s.Class.Name} there." : "";
    bool FarOff(Rules.BeamChanged q) => _view.Ship(q.Ship) is { } by && _view.Ship(q.Target) is { } held && OutOfReach(by, held) != "";
    /// <summary>The beam has hold of that one, or is on its way to it. While the battle stands a new order is not in its view yet: a beam that pulls at somebody else does not count.</summary>
    static bool Grips(Rules.ShipView s, int on) => s.Beam is { Holds: true } b && b.Target == on; static bool Reaches(Rules.ShipView s, int on) => s.Beam is { Power: > 0 } b && b.Target == on;
    /// <summary>What keeps the beam from working right now. The battle says it with its next tick; an order it has not taken yet is measured here, so that the ship never says it is on its way when it cannot do it. rule: m7-space-battle §22.2</summary>
    Rules.BeamBlock Shuts(Rules.ShipView s, Rules.ShipView foe) => !_newest.ContainsKey(s.Id) ? s.Beam?.Why ?? Rules.BeamBlock.None : _view.Data.Params.BeamShieldPercent > 0 && s.Class.ShieldMilli > 0 && s.Shield == 0 ? Rules.BeamBlock.Shield : Gap(s, foe) > _view.Data.Params.BeamReachM * 1000f ? Rules.BeamBlock.Reach : Rules.BeamBlock.None;
    /// <summary>For its line in the list and for the pointer: what the beam does with the one it was told to hold. Without a beam it fights on, and the line says whom; why there is none, the button says.</summary>
    string Beams(Rules.ShipView s, int on)
    {
        string his = _log.Ships[on].Class; if (_view.Ship(on) is not { } foe) return "Goes to hold the " + his; if (Grips(s, on)) return "Holds the " + his; if (Reaches(s, on)) return "Its beam takes the " + his; return Shuts(s, foe) switch { Rules.BeamBlock.Shield => $"Attacking the {his}. No beam now", Rules.BeamBlock.Broken => $"Attacking the {his}. Beam shot out", Rules.BeamBlock.Rock => $"A rock lies between it and the {his}", _ => "Goes to hold the " + his };
    }
    (string, string, bool) OnHeld(Rules.ShipView s, Rules.ShipView foe) => Grips(s, foe.Id) ? ("Holds it", "it cannot fly or jump", false) : Shuts(s, foe) switch { Rules.BeamBlock.Shield => ("Hold", "not while its own shield is down", true), Rules.BeamBlock.Rock => ("Hold", "a rock lies between", true), Rules.BeamBlock.Reach => ("Goes to hold it", $"{TooFar(s, foe)} too far yet", false), _ => ("Takes hold of it", "", false) };
    string TooFar(Rules.ShipView s, Rules.ShipView foe) => Math.Max(50, MathF.Round((Gap(s, foe) / 1000 - _view.Data.Params.BeamReachM) / 50) * 50) is var m && m >= 1000 ? $"{Km((int)m)} km" : $"{m:0} m";
    string Blocked(Rules.ShipView s, Rules.ShipView foe, Rules.BeamBlock why) => why switch { Rules.BeamBlock.Reach => $"The {foe.Class.Name} is {TooFar(s, foe)} too far.", Rules.BeamBlock.Rock => $"A rock lies between it and the {foe.Class.Name}.", Rules.BeamBlock.Unseen => $"Nobody sees the {foe.Class.Name} now.", Rules.BeamBlock.Shield => "No beam while its own shield is down.", _ => null };

    /// <summary>At the pointer, while it says whom the beam is to take.</summary>
    (string, string, bool)? OnHold()
    {
        int on = _edgeOver >= 0 ? _edgeOver : _under; if (on < 0 || Mine(on)) return ("Hold", "click the ship that is to stay", false); if (_chosen.Any(i => HoldsBy(i) == on)) return ("Hold", "it keeps this one", false); var way = HoldWay(on); if (way?.Why != null) return (Why(way.Why), "", true); return way?.Holds is not { } h ? ("Hold", $"the {_log.Ships[on].Class}", false) : h.HeldAt >= 0 ? ("Hold", $"in {Math.Max(1, (h.HeldAt - _view.Tick + 9) / 10)} s", false) : ("Hold", h.Why switch { Rules.BeamBlock.Rock => "a rock lies between", Rules.BeamBlock.Unseen => "nobody sees it", Rules.BeamBlock.Shield => "not while your own shield is down", _ => "too far yet" }, true);
    }

    /// <summary>What an enemy's or our own gear does to it or to us at this moment.</summary>
    string Special(Rules.ShipView s) => s.HeldBy is int by ? $"Held by {(Yours(by) ? "your" : "the")} {_log.Ships[by].Class}" : s.JumpHeld == Rules.JumpHold.Field ? "Cannot jump: your field" : s.Beam is { Holds: true, Target: >= 0 } b ? $"Its beam holds your {_log.Ships[b.Target].Class}" : s.Beam is { Power: > 0, Target: >= 0 } r ? $"Its beam reaches for your {_log.Ships[r.Target].Class}" : s.Field is { Holds: true } ? "Its field keeps you here" : s.Field is { Power: > 0 } ? "Its field builds up" : null;

    /// <summary>Under the clock, as long as an enemy field lets nobody of ours leave.</summary>
    string KeepsUs() => Over || _view.Trapped is not { } t ? "" : t.Ship >= 0 ? $"The {_log.Ships[t.Ship].Class}'s field keeps you here" : $"A field {From(t.Eighth)} keeps you here";
    /// <summary>The ship of ours whose field keeps the enemies here, once all that is left of them can hurt nobody. rule: m7-space-battle §21.5</summary>
    Rules.ShipView KeptBy => _harmless ? _view.Ships.FirstOrDefault(s => s.Side == Side && s.Field is { Holds: true }) : null; bool _harmless;
    /// <summary>The same place, the other way round: they can do nothing but go, and our own field does not let them. Nothing else tells why the battle does not end, for they may be out of sight (QA-216).</summary>
    string KeepsThem() => Over || Watching || KeptBy is not { } by || StillHere() is not { Length: > 0 } left ? "" : $"Your {by.Class.Name}'s field keeps the last {(left.Length == 1 ? "one" : Said(left.Length))} here\n{(_view.LetsGoAt >= 0 ? left.Length == 1 ? $"Hit it, or it goes in {Until(_view.LetsGoAt)} s" : $"Hit them, or they go in {Until(_view.LetsGoAt)} s" : $"{(left.All(l => _view.Ship(l.Id) != null) ? "Destroy" /* they are in plain sight (QA, 27 December 10:33) */ : "Find")} {(left.Length == 1 ? "it" : "them")}, or switch the field off")}"; // two short lines: the shade behind them is as wide as the fleets
    public string KeepsWho => _ready ? KeepsThem() : ""; // for the check
    /// <summary>One of eight directions, as the picture is turned now: "from the upper right".</summary>
    string From(int eighth)
    {
        float a = eighth * Mathf.Pi / 4; var way = Screen(_eye.Look + SpaceLog.Back(MathF.Sin(a), MathF.Cos(a)) * 1000) - Screen(_eye.Look); int k = Mathf.PosMod(Mathf.RoundToInt(MathF.Atan2(way.X, -way.Y) / (Mathf.Pi / 4)), 8); return "from " + new[] { "above", "the upper right", "the right", "the lower right", "below", "the lower left", "the left", "the upper left" }[k];
    }
    void Trapped(Rules.SideTrapped q) { if (q.On || Own().Count > 0) Put(-1, q.On ? $"An enemy field {From(q.Eighth)}: none of your ships can jump out{(_view.Reserve.IsDefaultOrEmpty ? "" : ", and none can come in,")} until its ship is gone." : $"{(q.Outrun ? "Nobody has caught them" : "The field is gone")}. Your ships can leave{(_view.Reserve.IsDefaultOrEmpty ? "" : ", and the others can come")}.", false); /* with nobody left there is nobody to leave (QA-218) */ }
    bool _heldTold, _letsTold;
    /// <summary>A ship of ours whose field lets them go in a moment, unless somebody hits one of them. rule: m7-space-battle §21.8</summary>
    string LetsGo(Rules.ShipView s) => s.Side == Side && s.Field is { Power: > 0 } && _view.LetsGoAt >= 0 ? $"Field lets go in {Until(_view.LetsGoAt)} s" : null;
    /// <summary>The first ship of ours that has come to the edge and finds the Deep shut: once in a battle, what it does until the field is gone. rule: m7-space-battle §21.7</summary>
    void TellHeld()
    {
        if (_view.LetsGoAt >= 0 && !_letsTold) { _letsTold = true; Put(-1, $"Nobody hits them: your field lets them go in {Until(_view.LetsGoAt)} seconds.", false); }
        if (_heldTold || Own().FirstOrDefault(s => s.JumpHeld == Rules.JumpHold.Field && s.HeldBy == null && Retreats(s.Id)) is not { } s) return;
        _heldTold = true; Put(s.Id, $"The Deep is shut: your {s.Class.Name} runs along the edge, away from their guns, until the field is gone.", false);
    }
    readonly HashSet<(int, int)> _held1 = new(); // who holds whom: a beam that was still on its way when it was called back is no news
    void Beamed(Rules.BeamChanged q)
    {
        string holder = Which(q.Ship), held = Which(q.Target); bool ours = Yours(q.Ship), had = q.What == Rules.BeamStep.Lost && _held1.Remove((q.Ship, q.Target)); switch (q.What)
        {
            case Rules.BeamStep.Lost when had && q.Why == Rules.BeamBlock.Order && _view.Ship(q.Target) != null: Put(q.Target, ours ? $"Your {holder} lets the {held} go." : $"Your {held} is free again.", false); break; // told to do something else, by its player
            case Rules.BeamStep.Holds: _held1.Add((q.Ship, q.Target)); Put(q.Target, ours ? $"Your {holder} holds the {held}: it cannot fly or jump." : $"The {holder}'s beam holds your {held}{(FarOff(q) ? $" too far off to hit back. {(Own().Count > 1 ? "Let another ship break its shield." : "It lets go when its shield breaks.")}" : ". Break its shield and it lets go.")}", false); break;
            case Rules.BeamStep.Lost when had && q.Why is Rules.BeamBlock.Reach or Rules.BeamBlock.Rock or Rules.BeamBlock.Broken or Rules.BeamBlock.Shield or Rules.BeamBlock.Gone && _view.Ship(q.Target) != null: Put(q.Target, ours ? $"Your {holder} has lost its hold on the {held}{(q.Why == Rules.BeamBlock.Rock ? ": a rock came between" : q.Why == Rules.BeamBlock.Broken ? ": its beam is shot out" : q.Why == Rules.BeamBlock.Shield ? ": its shield is down" : "")}." : $"Your {held} is free again.", false); break;
        }
    }
}
