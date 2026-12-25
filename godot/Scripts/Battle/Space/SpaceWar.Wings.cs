using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// Squadrons in the fight: the guns of ships fire at them like at ships (their slugs and shells are laid out in SpaceWar.cs and SpaceWar.Ciws.cs); what squadrons fire themselves is drawn by SpaceWing, only the holes their torpedoes tear are kept here.
public sealed partial class SpaceWar
{
    readonly int _many; int _wingShots; readonly List<SpaceLog.Shot> _flying = new(); readonly Dictionary<int, Vector3[]> _spots = new();
    bool Craft(int unit) => unit >= _many;
    /// <summary>How large a unit is drawn, in metres: a fighter far over life.</summary>
    Vector3 Body(int unit) => _k[unit].Size * _k[unit].Grown;

    /// <summary>Where the torpedoes of a pair strike their ship, in its own axes.</summary>
    public Vector3[] Spots(SpaceLog.Shot s)
    {
        if (_spots.TryGetValue(s.N, out var known)) return known; var foe = _f[s.At].Pose(s.Lands); var from = s.From >= 0 ? _f[s.From].Place(s.Fired) : s.Out; var way = foe.Basis.Transposed() * (from - foe.Origin);
        return _spots[s.N] = s.Shells.Select((q, i) => _k[s.At].Strike(-q.Along * _k[s.At].Length + (i - 0.5f) * 12, way)).ToArray();
    }

    /// <summary>What came in since the last tick from and at squadrons; a torpedo tears its hole when the log says that it struck the hull.</summary>
    void Wings(SpaceLog log)
    {
        for (; _wingShots < log.WingShots.Count; _wingShots++) if (log.WingShots[_wingShots] is { Gun: SpaceLog.Gun.Torpedo } s && !Craft(s.At)) _flying.Add(s);
        for (int i = _flying.Count - 1; i >= 0; i--)
        {
            var s = _flying[i]; if (s.End == SpaceLog.End.Flying) continue; _flying.RemoveAt(i); if (s.End != SpaceLog.End.Hull) continue; var spots = Spots(s);
            for (int k = 0; k < spots.Length; k++) if (s.Shells[k].Hit) { var l = Wounds[s.At]; int at = l.Count; while (at > 0 && l[at - 1].At > s.Lands) at--; l.Insert(at, new Wound(s.Lands, spots[k], SpaceScene.BurstWide(_k[s.At].Length) * 0.62f)); }
        }
    }
}
