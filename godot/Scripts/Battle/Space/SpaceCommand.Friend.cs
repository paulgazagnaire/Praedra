using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// A turret does not fire while a friend stands before its aim (order 162, sheet m7-space-battle §11.9). A gun that waits looks like a gun that sleeps, so the screen says why.
public sealed partial class SpaceCommand
{
    readonly Dictionary<int, (float Since, float Last, int Friend)> _hindered = new(); const float HinderedAfter = 0.4f; // seconds: a line does not blink with the ticks. That a friend who only flies past is no news the rules have seen to: half of the turrets, for two seconds (§11.9)

    /// <summary>For each chosen ship with guns that wait for a friend: a broken line from a gun to the friend, a short bar where the friend stops it, and the words beside it.</summary>
    void FriendLines()
    {
        foreach (int i in _chosen)
            if (_view.Ship(i) is { FriendInTheWay: >= 0 } s) { bool goes = _hindered.TryGetValue(i, out var old) && old.Friend == s.FriendInTheWay && _clock - old.Last < HinderedAfter; _hindered[i] = (goes ? old.Since : _clock, _clock, s.FriendInTheWay); }
        var said = new List<Vector2>();
        foreach (var (i, h) in _hindered.OrderBy(q => q.Key).ToArray())
        {
            if (h.Last > _clock || _clock - h.Last > HinderedAfter || !_chosen.Contains(i) || _view.Ship(i) is not { } s || h.Friend >= _s.Ships.Count || !Here(_s.Ships[h.Friend])) { _hindered.Remove(i); continue; }
            float lit = Math.Clamp((_clock - h.Since) / 0.25f, 0, 1) * (1 - Math.Clamp((_clock - h.Last) / HinderedAfter, 0, 1)); if (lit <= 0) continue;
            // the gun that waits with its aim where it is, if there is one: then the line is its line of fire. Otherwise its guns look for others whom no friend hides, and the line only goes to the friend
            var c = s.Class; var me = _s.Ships[i].Flight.Pose(_clock); var friend = _s.Ships[h.Friend].Flight.Pose(_clock); Vector3 from = Lifted(i), to = friend.Origin; int gun = Enumerable.Range(0, Math.Min(s.Guns.Length, c.Batteries.Length)).FirstOrDefault(b => s.Guns[b].Target >= 0 && c.Batteries[b].Mounts.Any(m => s.Waiting.Contains(c.Turrets[m].Id)), -1);
            if (gun >= 0 && s.Guns[gun].Target is var target && (_log.IsCraft(target) || _view.Ship(target) != null)) { var t = c.Turrets[c.Batteries[gun].Mounts.First(m => s.Waiting.Contains(c.Turrets[m].Id))]; from += me.Basis * new Vector3(t.AcrossMm / 1000f, 0, -t.AlongMm / 1000f); to = _log.IsCraft(target) ? LastAt(target) : _s.Ships[target].Flight.Place(_clock); }
            else { var d = (to - from).Normalized(); from += d * SpaceOutline.Reach(SpaceOutline.Of(_s.Ships[i].Kind, me, Towards(me.Origin)), me.Origin, d); }
            var way = to - from; way.Y = 0; float far = way.Length(); if (far < 1) continue; way /= far; float stops = far; var f = _log.Ships[h.Friend];
            for (float x = 0; x < far; x += 25) { var q = friend.Basis.Orthonormalized().Transposed() * (from + way * x - friend.Origin); if (Math.Abs(q.X) < f.Width / 2 + 40 && Math.Abs(q.Z) < f.Length / 2 + 40) { stops = x; break; } } // 40 m: the room a gun wants beside a friend
            var end = from + way * stops; var bar = new Vector3(-way.Z, 0, way.X) * (9 * Pixel(end)); if (stops > 6 * Pixel(end)) _over.Dashes(from, end, YourWay * (1.2f * lit), 2, 7, 6); _over.Line(end - bar, end + bar, YourWay * (1.6f * lit), 2.6f);
            // the words once for a crowd, and only where there is a line to read: beside a friend hull to hull they would lie on the names, and the ship's own line in the list says it anyway
            var at = Screen(end) + new Vector2(0, -14); if (stops < 50 * Pixel(end) || said.Any(q => Math.Abs(q.X - at.X) < 130 && Math.Abs(q.Y - at.Y) < 18)) continue; said.Add(at); Say(at, "Friend in the way", Blue with { A = lit });
        }
    }
}
