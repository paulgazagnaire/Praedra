using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

// For whom the battle stops when somebody comes into sight (Rose Weather and Night Shift as a stranger, 28 December: it stopped for the Writ, and not for two Decree II or for the Tender he had come for): --space-trial sights [setup=rose-weather] [seeds=1,2] [own=1] [for=300].
// Whole battles without pictures; everybody of theirs who is seen for the first time is written down, and every stop.
public partial class SpaceFilm
{
    IEnumerable<int> Sights()
    {
        string setup = Opt("setup", "rose-weather"); foreach (ulong seed in Opt("seeds", "1").Split(',').Select(ulong.Parse))
        {
            RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = setup, Opens = false, StopsAtContact = true, StopsForDying = false, ByHand = Dt, Led = true, Seed = seed }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0; if (_c.Paused) Hit(Key.Space);
            var seen = new Dictionary<int, float>(); var stops = new List<(float At, string Says)>(); bool stood = false; yield return 0;
            while (View.Result == null && _c.Clock < F("for", 300))
            {
                foreach (var s in View.Ships) if (s.Side != _c.Side) seen.TryAdd(s.Id, _c.Clock);
                if (_c.Paused) { if (!stood) stops.Add((_c.Clock, _c.WaitsSays.Trim())); stood = true; Hit(Key.Space); } else stood = false; yield return 0;
            }
            string Class(int i) => _c.Log.Ships[i].Class; bool Small(int i) => View.Data[Class(i)].Small; GD.Print($"     {setup}, seed {seed}:"); foreach (var g in seen.GroupBy(s => Mathf.FloorToInt(s.Value))) GD.Print($"       {g.First().Value,6:0.0} s  {string.Join(", ", g.Select(s => Class(s.Key)))}"); foreach (var (at, says) in stops) GD.Print($"       {at,6:0.0} s  STOP  {says}");
            const float Apart = 5; bool Told(int i, float at) => stops.Any(s => s.At >= at - Apart && s.At < at + Apart + 1.5f); var big = seen.Where(s => !Small(s.Key)).OrderBy(s => s.Value).ToArray();
            if (big.Length > 0) Check("it stops for the first of theirs who can break a shield", Told(big[0].Key, big[0].Value), $"{setup}, {seed}: {Class(big[0].Key)} at {big[0].Value:0.0} s");
            var duty = View.Scene.Task; if (duty is { Kind: Praedra.Core.SpaceBattle.SpaceTaskKind.Raid } && duty.Side == _c.Side && seen.Where(s => duty.Ships.Contains(s.Key)).OrderBy(s => s.Value).ToArray() is { Length: > 0 } aims) Check("and for what he came for", stops.Any(s => s.At >= aims[0].Value - 0.2f && s.At < aims[0].Value + Apart + 1.5f && s.Says.Contains(Class(aims[0].Key))), $"{setup}, {seed}: {Class(aims[0].Key)} at {aims[0].Value:0.0} s");
        }
    }
}
