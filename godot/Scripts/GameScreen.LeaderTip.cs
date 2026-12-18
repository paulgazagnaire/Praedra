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
    Control LeaderTip(CharacterRecord c)
    {
        var card = TipCard.Column(S.CharName(c.Id));
        TipCard.Section(card, "Stats",
            ("Leadership", Cm.EffectiveSkill(c, Skill.Leadership).ToString()),
            ("Combat", Cm.EffectiveSkill(c, Skill.Combat).ToString()),
            ("Espionage", Cm.EffectiveSkill(c, Skill.Espionage).ToString()),
            ("Diplomacy", Cm.EffectiveSkill(c, Skill.Diplomacy).ToString()));

        // rule: m5-characters-and-talent §Talent (Rank; Train Talent: the trainers, the students), as the plain hover's Talent lines
        var talent = new List<(string, string)>();
        if (KnownTalent(c) && Cm.RankOf(c) is TalentRank r) talent.Add((GameSession.RankWords(r), c.EffectiveTalent.ToString()));
        if (c.Side == Me && KnownTalent(c))
        {
            // a trainer brings a student towards their own Talent, never to it (TrainWords.StudentStep)
            if (Cm.IsTrainer(c)) talent.Add(("Can train up to", c.EffectiveTalent.ToString()));
            var from = TrainersFor(c);
            for (int i = 0; i < from.Count; i++) talent.Add((i == 0 ? "Can learn from" : null, $"{S.CharName(from[i].Id)} ({from[i].EffectiveTalent})"));
        }
        TipCard.Section(card, "Talent", talent.ToArray());

        var posts = PostsOf(c);
        TipCard.Section(card, "Command", ("Available ranks", posts.Count == 0 ? "none" : string.Join(", ", posts)));
        return card;
    }
}
