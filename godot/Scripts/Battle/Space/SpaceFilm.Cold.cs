using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The ring of a cold shield (order 136): --space-trial cold setup=no-cover seed=1 [shots=DIR]. In no-cover the player comes out of the Deep, in the-convoy the enemy does.
public partial class SpaceFilm
{
    IEnumerable<int> Colds()
    {
        string setup = _c.Setup; ulong seed = (ulong)F("seed", 1); RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = false, ByHand = Dt, Led = true, Seed = seed }); MoveChild(_c, 0);
        while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (_c.Paused) Hit(Key.Space);
        int all = View.Data.Params.ColdShieldTicks, asked = 0, cold = 0, warm = 0; var kept = new HashSet<string>(); var last = new Dictionary<int, (float Full, int At)>(); float falls = 0; bool Has(Rules.ShipView s) => s.Class.ShieldMilli > 0 && _c.Scene.RingOf(s.Id) is not null;
        while (View.Result == null && _c.Clock < 420 && kept.Count(k => k.StartsWith("warm")) < 2)
        {
            yield return 0; foreach (var s in View.Ships.Where(Has))
            {
                var (full, thin) = _c.Scene.RingOf(s.Id).Value; float there = s.Shield / (float)s.Class.ShieldMilli; bool own = s.Side == View.Side; string who = own ? "own" : "enemy"; asked++; int since = last.TryGetValue(s.Id, out var was) && was.At > 0 ? View.Tick - was.At : -1;
                if (s.WarmAt != 0) { cold++; if (thin < 0.99f || Math.Abs(full - there) > 0.06f) falls++; } else if (since > 12) { warm++; if (thin > 0.01f) falls++; }
                string now = s.WarmAt < 0 ? "cold" : s.WarmAt > 0 && Math.Abs(1 - (s.WarmAt - View.Tick) / (float)all - 0.5f) < 0.03f ? "half" : s.WarmAt == 0 && since is > 12 and < 40 ? "warm" : "";
                if (s.WarmAt != 0) last[s.Id] = (full, View.Tick);
                if (now != "" && !s.Class.Small && kept.Add($"{now}-{who}")) { GD.Print($"     {now} {who} {s.Class.Name} at {_c.Clock:0} s: shield {there:0.00}, ring {full:0.00}, thin {thin:0.00}, \"{(own ? _c.RowSays(s.Id) : "")}\""); Over(_c.Scene.Ships[s.Id].Flight.Place(_c.Clock) with { Y = 0 }, 5000, 0); foreach (int i in Wait(0.3f)) yield return i; if (!own && now is ("cold" or "half") && _c.FoeSays.StartsWith(s.Class.Name) && s.Systems.All(d => d == 0)) Check("the card of an enemy says that its shield is cold", _c.FoeSays.Contains("shield is cold"), _c.FoeSays); foreach (int i in Keep($"cold-{setup}-{who}-{now}")) yield return i; break; }
            }
        }
        Check("a ship with a cold shield was seen", cold > 50, $"{cold} of {asked}"); Check("one that got warm too", warm > 50, $"{warm} of {asked}"); Check("every ring is as cold and as full as the shield", falls == 0, $"{falls} of {asked} wrong"); Check("the row of a ship says it", kept.Contains("cold-own") || kept.Contains("cold-enemy"), string.Join(" ", kept));
    }
}
