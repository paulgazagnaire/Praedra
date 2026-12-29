using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

// Who destroyed a ship of his: the news when it happens and the card at the end name the same one (QA-264, The Roll Call: "Your Rake: lost to the Decree", and on the card "Mandate, destroyed a Rake"): --space-trial killers [setup=the-roll-call] [seed=1] [own=].
// A whole battle without pictures; every ship of his that is lost is asked about twice.
public partial class SpaceFilm
{
    IEnumerable<int> Killers()
    {
        RemoveChild(_c); _c.QueueFree(); AddChild(_c = new SpaceCommand { Setup = Opt("setup", "the-roll-call"), Opens = false, StopsAtContact = false, StopsForDying = false, ByHand = Dt, Led = true, Seed = (ulong)F("seed", 1) }); MoveChild(_c, 0); while (!_c.Raised) yield return 0; for (int i = 0; i < 6; i++) yield return 0;
        var said = new Dictionary<int, string>(); var own = Mine().ToHashSet(); if (_c.Paused) Hit(Key.Space);
        while (View.Result == null && _c.Clock < F("for", 1200))
        {
            if (_c.Paused) Hit(Key.Space); yield return 0;
            foreach (int ship in _c.Log.Deaths.Select(d => d.Ship).Where(i => _c.Log.Ships.Any(s => s.Id == i && s.Hand) && !said.ContainsKey(i)).Distinct().ToArray()) { yield return 0; said[ship] = _c.NewsOf(ship); }
        }
        for (int i = 0; i < 40 && _c.Host.Ended == null; i++) yield return 0; var b = _c.Host.Ended; Check("the battle has ended", b != null, $"{_c.Clock:0} s"); if (b == null) yield break; int asked = 0, unseen = 0;
        foreach (var (ship, line) in said)
        {
            var gone = b.Ships.First(s => s.Id == ship); int by = SpaceAccount.Killer(b, gone); string cls = by < 0 ? "nobody" : b.Ships.First(s => s.Id == by).Class.Name; int share = by < 0 ? 0 : SpaceAccount.Took(b, b.Ships.First(s => s.Id == by), gone);
            long wing = by < 0 ? 0 : b.Fighters.Where(f => SpaceAccount.Launched(b, f) == by).Sum(f => b.HullShot(f.Id, ship)), guns = by < 0 ? 0 : b.HullShot(by, ship); string who = wing > guns ? "squadrons" : cls; GD.Print($"     {gone.Class.Name} ({ship}): \"{line}\"; the card counts it for the {cls}{(wing > guns ? "'s squadrons" : "")}, {share} of 100 of its hull; the last shell was from {gone.DestroyedBy}");
            if (line == null || !line.Contains(" to ") || line.Contains("out of sight")) { unseen++; continue; } string to = line[line.IndexOf(" to ", StringComparison.Ordinal)..]; asked++; Check("and they mean the same ship, also when squadrons did it", _c.LostToWhom(ship) == by, $"{line} / {cls} {by}, the news {_c.LostToWhom(ship)}"); Check("the news and the card name the same one", to.Contains(who) || wing > guns && to.Contains("bombers"), $"{line} / {who}");
        }
        Check("there were such ships", asked > 0, $"{asked}, {unseen} without a name");
    }
}
