using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Characters;

namespace PraedraViewer;

/// <summary>
/// A leader's hover card, built from Paul's Paper frame "Character-tooltip-info" (2026-12-18): the name, then Stats (leadership, combat,
/// espionage, diplomacy), Talent (rank and Talent, what a trainer can train, who they can learn from) and Command (the posts they can hold).
/// A section with nothing to say is left out (the frame shows only Cassia Ravilla, who has all three). What the card reads is what the plain
/// hover read before (<see cref="LeaderHover"/>), so nothing new is shown about the other side. Screens only.
/// </summary>
public partial class GameScreen
{
    /// <summary>The card; <paramref name="canDrag"/>, <paramref name="mission"/> and <paramref name="landing"/> feed its last, untitled
    /// notes, as they fed the plain hover's last lines.</summary>
    Control LeaderTip(CharacterRecord c, bool canDrag, bool mission, string landing = null)
    {
        var card = TipCard.Column(S.CharName(c.Id));
        TipCard.Section(card, "Stats",
            ("Leadership", Cm.EffectiveSkill(c, Skill.Leadership).ToString()),
            ("Combat", Cm.EffectiveSkill(c, Skill.Combat).ToString()),
            ("Espionage", Cm.EffectiveSkill(c, Skill.Espionage).ToString()),
            ("Diplomacy", Cm.EffectiveSkill(c, Skill.Diplomacy).ToString()));

        // rule: m5-characters-and-talent §Talent (Rank; Train Talent: the trainers, the students), as the plain hover's Talent lines
        var talent = new List<(string, string)>();
        var from = new List<CharacterRecord>();
        if (KnownTalent(c) && Cm.RankOf(c) is TalentRank r) talent.Add((GameSession.RankWords(r), c.EffectiveTalent.ToString()));
        if (c.Side == Me && KnownTalent(c))
        {
            // Paul's words; a trainer brings a student towards their own Talent, never to it (TrainWords.StudentStep), so the most a
            // student can reach is one below it
            if (Cm.IsTrainer(c)) talent.Add(("Can train up to", (c.EffectiveTalent - 1).ToString()));
            from = TrainersFor(c);
            for (int i = 0; i < from.Count; i++) talent.Add((i == 0 ? "Can learn from" : null, $"{S.CharName(from[i].Id)} ({from[i].EffectiveTalent})"));
        }
        TipCard.Section(card, "Talent", talent.ToArray());

        var posts = PostsOf(c);
        TipCard.Section(card, "Command", ("Available ranks", posts.Count == 0 ? "none" : string.Join(", ", posts)));

        // not in Paul's frame: the plain hover's other lines, so the card still says who trains here, where the trainers are, how to
        // get a leader off a fleet, and that a drag and a right-click do something (Ponytail on #641)
        var notes = new List<string>();
        if (c.Side == Me && KnownTalent(c))
        {
            if (Cm.IsTrainer(c))
            {
                notes.Add(TrainWords.CanTrainHere(StudentsNear(c).Select(x => WhoOf(x, Cm.LocationOf(c))).ToList(), c.EffectiveTalent));
                if (Cm.Params.TalentDiscovery == TalentDiscoveryMode.Trainer) notes.Add(TrainWords.Wakes); // rule: §Talent (Talent discovery: trainers awaken)
            }
            var who = from.Select(t => WhoOf(t, Cm.LocationOf(c))).ToList();
            if (who.Any(w => w.Where != null || w.Busy != null) && TrainWords.CanLearnFrom(who) is string learn) notes.Add(learn);   // where they are
        }
        if (landing != null) notes.Add(landing);
        if (canDrag) notes.Add(TrainWords.Drag(posts.Count > 0));
        if (mission) notes.Add(TrainWords.RightClick(TrainPartners(c.System, c.Id) != null));
        TipCard.Notes(card, notes);
        return card;
    }
}
