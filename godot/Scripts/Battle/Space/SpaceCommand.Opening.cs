using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// The way in (57-played-by-hand, point 3): the picture opens on the far side of the field, where the enemy ships come out of the Deep; then the camera glides over the field to the player's own. Any key or click goes there at once. The battle stands still all the while.
public partial class SpaceCommand
{
    /// <summary>The checks that begin with an order switch it off.</summary>
    public bool Opens = true;
    const float First = 0.7f, Staggers = 0.4f, Looks = 2.5f, Home = 2.5f, Hurries = 0.6f; // seconds: until the first ring opens, from one ship to the next, that the camera stays from then on, to the player's ships, and there after a click
    float _open = -1, _leaves; (Vector3 Look, float Across) _home; bool _homewards; Rules.MarkView[] _comes = []; string _cameOut;
    /// <summary>It is going on: neither lists nor orders yet.</summary>
    public bool Opening => _open >= 0;
    float _opened = -9; const float Lately = 0.35f; /// <summary>It has only just ended: a key or a click that was meant to skip it does nothing.</summary>
    bool TooLate => _real - _opened < Lately;

    void OpenUp()
    {
        if (!Opens || Fought > 0 || _view.Tick > 0 || _view.Marks.IsEmpty) return; _comes = _view.Marks.OrderByDescending(m => m.Class.LengthMm).ThenBy(m => m.Id).ToArray(); _open = 0; _homewards = false; _home = (_eye.Look, _eye.Across); _leaves = First + Looks + Staggers * (_comes.Length - 1) / 2;
        foreach (var m in _comes) { var s = _s.Ships[m.Id]; s.Stands = Pose(Place(m.Motion), Deg(m.Motion.H)); s.Comes = -1; s.Goes = 1; }
        var all = _comes.Select(m => Place(m.Motion)).ToArray(); var mid = all.Aggregate(Vector3.Zero, (a, b) => a + b) / all.Length; float wide = all.Max(p => p.DistanceTo(mid)) * 2; _eye.Set(mid, Math.Clamp(wide * 1.9f + 2200, 4200, SpaceEye.Fighting), 0); _s.Look = _eye.Look; _s.Across = _eye.Across;
        var kinds = _comes.GroupBy(m => m.Class.Name).Select(g => g.Count() > 1 ? $"{g.Count()} {g.Key}s" : (g.Key[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? "an " : "a ") + g.Key).ToArray(); string who = kinds.Length == 1 ? kinds[0] : string.Join(", ", kinds[..^1]) + " and " + kinds[^1]; _cameOut = $"{char.ToUpperInvariant(who[0])}{who[1..]} {(_comes.Length == 1 ? "has" : "have")} come out of the Deep.";
    }

    /// <summary>In every picture until the camera is with the player's ships.</summary>
    void OpenOn(float dt)
    {
        if (!Opening) return; float was = _open; _open += dt; if (was < First + 0.9f && _open >= First + 0.9f) Say();
        for (int i = 0; i < _comes.Length; i++) { var s = _s.Ships[_comes[i].Id]; s.Comes = _open - First - i * Staggers; s.Goes = 1 - Mathf.SmoothStep(_leaves + 0.6f, _leaves + 1.6f, _open); }
        if (!_homewards && _open >= _leaves) Homewards(Home); if (_homewards && _open >= _leaves + Home) Stop();
        void Stop() { _open = -1; _opened = _real; foreach (var m in _comes) _s.Ships[m.Id].Stands = null; }
    }
    void Say() { if (_cameOut == null) return; Put(_comes[0].Id, _cameOut, false); _cameOut = null; }
    void Homewards(float takes) { _homewards = true; _leaves = _open + takes - Home; _eye.Go(look: _home.Look, across: _home.Across, takes: takes, arc: takes >= Home ? 0.5f : 0); }

    /// <summary>A key, a click or two fingers: the player has seen enough.</summary>
    void Skip() { Say(); if (_homewards && _open >= _leaves + Home - Hurries) return; Homewards(Hurries); }
}
