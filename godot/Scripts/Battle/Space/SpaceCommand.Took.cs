using System.Collections.Generic;
using System.Linq;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Who takes a ship's hull (69-the-big-night, reports/silent-powers-collective.md, 1): a Barricade was gone seconds after its shield, under two waves of torpedoes, and the battle said "guns hit" and "lost". Who loses his biggest ship reads now that bombers were near when
// the shield fell, that they are on it, and who took most of the hull.
public partial class SpaceCommand
{
    const int TookTicks = 300; const float BombersNear = 5000; const int BombersMany = 2; // what was done in the last 30 seconds counts; metres: a bomber is over the ship ten seconds later at the most; one alone is no wave
    readonly Dictionary<int, List<(int Tick, string Who, long Hull)>> _took = new();
    /// <summary>A shell or a torpedo took hull from a ship of the player's.</summary>
    void Took(Rules.TurnLanded l, int by, Rules.GunKind gun)
    {
        if (l.Hull <= 0 || l.Target < 0 || _log.IsCraft(l.Target) || !Yours(l.Target)) return; if (!_took.TryGetValue(l.Target, out var all)) _took[l.Target] = all = new(); all.RemoveAll(t => l.Tick - t.Tick > TookTicks);
        string who = gun == Rules.GunKind.Torpedo ? "bombers" : by < 0 ? "somebody out of sight" : _log.IsCraft(by) ? "squadrons" : _log.Ships.Count(o => !o.Hand && o.Class == _log.Units[by].Class) == 1 ? $"the {_log.Units[by].Class}" : SpaceDeed.Many([_log.Units[by].Class]); all.Add((l.Tick, who, l.Hull)); var key = (l.Target, gun == Rules.GunKind.Torpedo ? "torpedoes" : by < 0 ? "" : _log.IsCraft(by) ? "squadrons" : _log.Units[by].Class); var (sum, those) = _tookAll.GetValueOrDefault(key); if (those == null) those = new(); those.Add(by); _tookAll[key] = (sum + l.Hull, those);
    }
    readonly Dictionary<(int Ship, string Who), (long Hull, HashSet<int> By)> _tookAll = new(); // the same over the whole battle, by class of the shooter, and which ones
    /// <summary>The end card of a lost battle always says why (the Admiral, order 200): when nothing stands out, what killed the ship that was worth most, with its share of the hull: "Torpedoes took 48 of 100 of your Edict." Null: no ship of his was lost, then the task says it.</summary>
    public string WhatKilled()
    {
        var dead = _log.Deaths.Where(d => !_log.IsCraft(d.Ship) && Yours(d.Ship)).Select(d => d.Ship).Distinct().OrderByDescending(i => _view.Data[_log.Ships[i].Class].Worth).ThenBy(i => i).ToArray(); foreach (int i in dead)
        {
            var by = _tookAll.Where(t => t.Key.Ship == i).OrderByDescending(t => t.Value.Hull).ThenBy(t => t.Key.Who, System.StringComparer.Ordinal).ToArray(); if (by.Length == 0) continue; long share = System.Math.Clamp(by[0].Value.Hull * 100 / _view.Data[_log.Ships[i].Class].HullMilli, 1, 100);
int many = by[0].Value.By.Count; bool only = _log.Ships.Count(o => !o.Hand && o.Class == by[0].Key.Who) == 1;
            string who = by[0].Key.Who switch { "torpedoes" => "Torpedoes", "squadrons" => "The guns of their squadrons", "" => "Guns that nobody saw", var guns => $"The guns of {(only ? $"the {guns}" : many == 1 ? $"one {guns}" : $"{Said(many)} {guns}s")}" }; return $"{who} took {share} of 100 of your {Which(i)}.";
        }
        return null;
    }
    /// <summary>"bombers and the Decree": who took most of its hull, and the next one when that one did at least half as much; empty: nobody knows.</summary>
    string TakenBy(int ship)
    {
        var all = (_took.GetValueOrDefault(ship) ?? []).GroupBy(t => t.Who).Select(g => (Who: g.Key, Hull: g.Sum(t => t.Hull))).OrderByDescending(g => g.Hull).ThenBy(g => g.Who, System.StringComparer.Ordinal).ToArray();
        return all.Length == 0 ? "" : all.Length > 1 && all[1].Hull * 2 >= all[0].Hull ? $"{all[0].Who} and {all[1].Who}" : all[0].Who;
    }
    /// <summary>How many enemy bombers the player sees near this ship. Whether they have torpedoes left nobody knows of an enemy's.</summary>
    int BombersBy(int ship) => _view.Ship(ship) is not { } s ? 0 : _view.Fighters.Count(f => f.Side != s.Side && f.Motion is { } m && _view.Data[f.Class.Name].Fighter is { Torpedoes: > 0 } && Place(m).DistanceTo(Place(s.Motion)) < BombersNear);
    /// <summary>Behind "shield down": the bombers that are near then. They come at once, that is what they waited for.</summary>
    string AndBombers(int ship) { int near = Yours(ship) && !Watching && !_bombs.Any(b => b.Go) /* they go for one ship then, and the red line says so: beside "Ten bombers go for your Edict" stood "Your Decree: shield down, 10 bombers near" */ ? BombersBy(ship) : 0; if (near < BombersMany || BombsTold(ship)) return ""; _said[(ship, OnIt)] = _clock; return $", {near} bombers near"; }
    const string OnIt = "bombers on it";
}
