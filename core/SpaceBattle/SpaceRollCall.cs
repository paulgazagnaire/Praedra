using System.Collections.Immutable;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The names of the dead that are read out while a ship of theirs stands at the place a named fight is about, and what the Admiral of that side says when the last one has been read: <c>data/design/space-roll-call.csv</c>.
/// Words for the screen only, no rule reads them. rule: m7-space-battle §31.9
/// </summary>
/// <param name="By">Whoever has the last word; it is heard only when this one leads the fleet that has taken the place.</param>
public sealed record SpaceRollCall(ImmutableArray<string> Names, string By, string Last)
{
    public const string File = "space-roll-call.csv";
    /// <summary>A name with what they were is no longer than this: it stands beside a wreck in the middle of a battle.</summary>
    public const int MostLetters = 34;

    /// <summary>The names of this fight, in their order. Null: in this fight nobody is called.</summary>
    /// <param name="designDir">The folder <c>data/design</c>.</param>
    public static SpaceRollCall? Load(string designDir, string fight)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("fight", "order", "words", "said_by", "source");
        var names = ImmutableArray.CreateBuilder<string>(); string by = "", last = "";
        for (int r = 0; r < t.RowCount; r++)
        {
            if (t.Get(r, "fight").Trim() != fight) continue;
            string words = t.Get(r, "words").Trim(), who = t.Get(r, "said_by").Trim();
            if (last != "") throw new DataLoadException($"{t.Where(r)}: nothing is read after the last word.");
            if (who != "") { (by, last) = (who, words); if (words.Length is 0 or > SpaceLeaders.MostLetters) throw new DataLoadException($"{t.Where(r)}: a line has 1 to {SpaceLeaders.MostLetters} letters."); continue; }
            if (words.Length is 0 or > MostLetters) throw new DataLoadException($"{t.Where(r)}: a name has 1 to {MostLetters} letters.");
            if (t.Get(r, "order").Trim() != $"{names.Count + 1}") throw new DataLoadException($"{t.Where(r)}: this is name {names.Count + 1}.");
            names.Add(words);
        }
        return names.Count == 0 ? null : new SpaceRollCall(names.ToImmutable(), by, last);
    }

    /// <summary>So many names have been begun when a ship has stood there for so many of the ticks it takes: the first at once, and the last one has as long as every other before the place is taken.</summary>
    public int Read(int ticks, int takes) => ticks <= 0 ? 0 : (int)Math.Min(Names.Length, (long)(ticks - 1) * Names.Length / Math.Max(1, takes) + 1);
}
