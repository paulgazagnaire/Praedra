using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Data;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// What one hears of the space battle (order 131). data/design/space-sounds.csv says which event plays which file of res://audio/space/, how loud, how deep for a big ship and how high for a small one: a new sound is one row and one file.
/// A row without a file is silent. It knows nothing of the battle: SpaceCommand.Sound.cs tells it what happens where, and only what the player may know.
/// Nothing here draws from the battle's dice, so a battle with sound and one without are the same.
/// </summary>
public sealed partial class SpaceSounds : Node
{
    /// <summary>One row of the table. Big, Small: speed of the file, and with it its pitch, for a ship of <see cref="BigShip"/> and of <see cref="SmallShip"/>. AtOnce: so many of them at the same time at the most. Weight: who has to go when all voices are taken.</summary>
    public sealed record Row(string Event, AudioStream File, float Level, float Big, float Small, int AtOnce, int Weight);
    /// <summary>Something that is heard as soon as the picture shows it. Who: the ship it belongs to, several at once are one blow; -1: nobody's.</summary>
    readonly record struct Due(Row Row, float At, int Who, Vector3 Place, float Length);
    sealed class Voice { public AudioStreamPlayer Player; public Row Row; public float Began = -9, Ends = -9, Loud, Fades = -1; public bool Tried; }

    const string File = "space-sounds.csv", Folder = "res://audio/space/";
    const int Voices = 24; // order 131, 5
    public const float SmallShip = 600, MiddleShip = 900, BigShip = 1600; // metres: a Warrant 1.15 and a Barricade 0.8, which leaves 1.0 to the Mandate with its 900 (order 131, 3)
    const float Wavers = 0.04f, Louder = 1.5f; // every shot a little higher or lower, and so many decibels louder or softer (order 131, 3)
    const float OneBlow = 0.15f, MostBlow = 4; // seconds in which the turns of one ship are one blow, and decibels that adds at the most (order 131, 2, which said 0.3: by then the first sound has died down, and a salvo flashed that nobody heard; the Admiral, 26 December, 22:53)
    const float Farther = 12, Outside = 6, Aside = 0.6f; // decibels less with the whole field in the picture, and for a ship outside the picture; how far to one side (order 131, 4)
    public const float Least = 12; // decibels a shot loses at the most, wherever it is: one gun alone is never under -30 LUFS (the Admiral, 25 December, 23:55)
    const float Quiet = 0.2f, Low = 10, Ceiling = -3.5f; // seconds until it is silent in a pause (order 131, 6); decibels less for "low", which is half as loud; the loudest the whole mix gets
    const float TooLate = 0.3f; // seconds: what the picture has long shown is not heard any more
    const float Dies = 40; // decibels a sound has lost at its end, more or less: with that the oldest and farthest voice is the one to be taken away
    const int Sides = 3; // places to each side of the middle

    Row[] _fires, _ofShips; Dictionary<(Rules.GunKind, Rules.ShellEnd), Row> _hits; readonly List<Due> _due = new(); readonly Voice[] _voices = new Voice[Voices]; readonly Dictionary<(Row, int), (Voice Voice, float At, int Many)> _blows = new(); float _now; int _count;

    // ---------------------------------------------------------------- the table

    /// <summary>What can be heard of a ship itself, by its name in the table.</summary>
    public enum Of { ShieldDown, ShieldUp, ShipDestroyed, SquadronDestroyed, ShipJumps }
    static string Named(Enum e) => string.Concat(e.ToString().Select((c, i) => i > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : $"{char.ToLowerInvariant(c)}"));

    /// <summary>Every row is checked, those without a file too: a wrong word is found at the start and not when nobody hears anything.</summary>
    public static SpaceSounds Load(string designDir)
    {
        var t = CsvTable.Load(System.IO.Path.Combine(designDir, File)); t.Require("event", "file", "level_db", "pitch_big", "pitch_small", "at_once", "weight", "tag", "source"); var rows = new Dictionary<string, Row>(StringComparer.Ordinal); var missing = new List<string>();
        for (int r = 0; r < t.RowCount; r++)
        {
            string name = t.Get(r, "event").Trim(), file = t.Get(r, "file").Trim(); if (t.Get(r, "tag").Trim() == "") throw new DataLoadException($"{t.Where(r)}: '{name}' has no tag.");
            float Number(string column, float least) => float.TryParse(t.Get(r, column), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) && n >= least ? n : throw new DataLoadException($"{t.Where(r)}: '{column}' of '{name}' must be a number, {least} or more.");
            var sound = file != "" && ResourceLoader.Exists(Folder + file) ? GD.Load<AudioStream>(Folder + file) : null; if (file != "" && sound == null) { missing.Add(file); GD.PushError($"{t.Where(r)}: there is no {Folder}{file}: '{name}' stays silent."); } // no battle fails for want of a sound
            var row = new Row(name, sound, Number("level_db", -60), Number("pitch_big", 0.1f), Number("pitch_small", 0.1f), (int)Number("at_once", 1), (int)Number("weight", 0)); if (!rows.TryAdd(name, row)) throw new DataLoadException($"{t.Where(r)}: '{name}' is there twice.");
        }
        Row Take(string name) => rows.Remove(name, out var row) ? row : null; var s = new SpaceSounds { Name = "Sounds", Missing = missing, _fires = Enum.GetValues<Rules.GunKind>().Select(g => Take($"{Named(g)} fires")).ToArray(), _ofShips = Enum.GetValues<Of>().Select(o => Take(Named(o))).ToArray(), _hits = new() };
        foreach (var g in Enum.GetValues<Rules.GunKind>()) foreach (var e in Enum.GetValues<Rules.ShellEnd>()) if (Take($"{Named(g)} hits {Named(e)}") is { } hit) s._hits[(g, e)] = hit;
        return rows.Count == 0 ? s : throw new DataLoadException($"{File}: nothing in the battle is called '{rows.Keys.Order(StringComparer.Ordinal).First()}'.");
    }

    // ---------------------------------------------------------------- how loud the player wants it

    public static readonly string[] Choices = ["off", "low", "full"]; static int _choice = 2, _on = 2;
    /// <summary>Off, low or full, kept with what the field shows (SpaceCommand.Shows.cs).</summary>
    public static int Choice { get => _choice; set { _choice = Math.Clamp(value, 0, Choices.Length - 1); if (_choice > 0) _on = _choice; } }
    /// <summary>Off, and back to what it was before.</summary>
    public static void Toggle() => Choice = Choice > 0 ? 0 : _on;
    /// <summary>What it was before he turned it off is kept too: whoever wants it low gets it low again tomorrow.</summary>
    public static void Keep(ConfigFile c) { c.SetValue("sound", "level", Choices[Choice]); c.SetValue("sound", "before off", Choices[_on]); }
    public static void AsKept(ConfigFile c) { foreach (string what in new[] { "before off", "level" }) if (Array.IndexOf(Choices, c.GetValue("sound", what, "full").AsString()) is >= 0 and var i) Choice = i; }

    // ---------------------------------------------------------------- what happens

    public void Fires(Rules.GunKind gun, float at, int who, Vector3 place, float length) => Add(_fires[(int)gun], at, who, place, length);
    public void Hits(Rules.GunKind gun, Rules.ShellEnd end, float at, int who, Vector3 place, float length) => Add(_hits.GetValueOrDefault((gun, end)), at, who, place, length);
    public void Ship(Of what, float at, int who, Vector3 place, float length) => Add(_ofShips[(int)what], at, who, place, length);
    void Add(Row row, float at, int who, Vector3 place, float length) { if (row?.File != null) _due.Add(new(row, at, who, place, length)); }

    /// <summary>For the check: what was heard, when, and where to; null: nobody keeps it. Lifts: it made the blow of its ship louder and has no voice of its own; Dropped: too late, or every voice was needed more.</summary>
    public List<(string Event, int Who, float At, float Now, string How, float Loud, float Pitch, float Pan)> Heard;
    /// <summary>For the check, while <see cref="Heard"/> is kept: the loudest that has come out of the battle's channel, in decibels, measured by the engine. A sound that plays and gives nothing shows itself here.</summary>
    public float Loudest { get; private set; } = -200;
    /// <summary>For the check: files the table names and nobody has put there.</summary>
    public IReadOnlyList<string> Missing { get; private init; }
    /// <summary>For the check: voices that sound now.</summary>
    public int Sounding => _voices.Count(v => v != null && v.Ends > _now);

    /// <summary>In every picture, after the camera has moved. clock: the moment of the battle that is drawn; pace: its seconds in one of the player's; silent: the battle stands, or the picture has a time of its own. where: how many decibels a place loses, and how far to the side it is, -1 to 1.</summary>
    public void Step(float dt, float clock, float pace, bool silent, Func<Vector3, (float Loss, float Pan)> where) { long from = System.Diagnostics.Stopwatch.GetTimestamp(); Hear(dt, clock, pace, silent, where); Took = System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds; }
    /// <summary>For the check: what the last picture cost here, in milliseconds.</summary>
    public double Took { get; private set; }
    void Hear(float dt, float clock, float pace, bool silent, Func<Vector3, (float Loss, float Pan)> where)
    {
        _now += dt; foreach (var v in _voices)
        {
            if (v == null || v.Ends <= _now) continue; if ((silent && !v.Tried || Choice == 0) && v.Fades < 0) v.Fades = 0; if (v.Fades < 0) continue;
            v.Fades += dt; if (v.Fades >= Quiet) { v.Player.Stop(); v.Ends = _now; } else v.Player.VolumeDb = v.Loud + Mathf.LinearToDb(1 - v.Fades / Quiet);
        }
        if (Heard != null) Loudest = Math.Max(Loudest, AudioServer.GetBusPeakVolumeLeftDb(AudioServer.GetBusIndex(Bus), 0));
        if (silent || _due.Count == 0) return; // what the battle has already said is heard when it goes on, together with its flash
        int left = 0; for (int i = 0; i < _due.Count; i++)
        {
            var d = _due[i]; if (d.At > clock) { _due[left++] = d; continue; }
            if (Choice == 0 || (clock - d.At) / Math.Max(0.1f, pace) > TooLate) { if (Choice > 0) Heard?.Add((d.Row.Event, d.Who, d.At, clock, "dropped", 0, 0, 0)); continue; } Play(d, clock, where);
        }
        _due.RemoveRange(left, _due.Count - left);
    }

    /// <summary>While it loads: everything a first shot needs is done once, too softly to be heard, so that the first shot of the battle does not hold up its picture. What the battle has told until now was before the first picture (it goes on after quitting, or a film begins in the middle): nobody hears that.</summary>
    public void Warm(Func<Vector3, (float Loss, float Pan)> where)
    {
        _due.Clear(); if (First is not { } row) return; Add(row with { Level = -100 }, 0, 0, Vector3.Zero, BigShip); Add(row with { Level = -100 }, 0, 0, Vector3.Zero, BigShip); Hear(0, 0, 1, false, where); Hear(0, 0, 1, true, where); foreach (var v in _voices) if (v.Ends > _now) { v.Player.Stop(); v.Ends = _now; } _blows.Clear();
    }

    Row First => _fires.Concat(_ofShips).Concat(_hits.Values).FirstOrDefault(r => r?.File != null);
    /// <summary>For the switch on the "?" page: one gun of a Mandate there, as loud as he has just chosen, in the pause too. So he need not wait for the first shot of a battle to know what he chose.</summary>
    public void Try(Vector3 place, Func<Vector3, (float Loss, float Pan)> where) { if (Choice > 0 && First is { } row && Play(new(row, 0, -1, place, MiddleShip), 0, where) is { } v) v.Tried = true; }

    /// <summary>The voice that plays it; null: none of its own.</summary>
    Voice Play(in Due d, float clock, Func<Vector3, (float Loss, float Pan)> where)
    {
        if (d.Who >= 0 && _blows.TryGetValue((d.Row, d.Who), out var b) && clock - b.At < OneBlow && b.Voice.Row == d.Row && b.Voice.Ends > _now && b.Voice.Fades < 0)
        {
            b.Voice.Loud += Blow(b.Many + 1) - Blow(b.Many); b.Voice.Player.VolumeDb = b.Voice.Loud; _blows[(d.Row, d.Who)] = (b.Voice, b.At, b.Many + 1); Heard?.Add((d.Row.Event, d.Who, d.At, clock, "lifts", b.Voice.Loud, 0, 0)); return null;
        }
        // two rows of numbers that never repeat and never stay near the last one, instead of dice: 1/golden ratio, 1/plastic number
        _count++; float Turn(double step) => (float)(_count * step % 1 * 2 - 1); var (loss, pan) = where(d.Place); float loud = d.Row.Level + Louder * Turn(0.7548776662466927) - Math.Min(Least - Louder, loss) - (Choice == 1 ? Low : 0), pitch = Pitch(d.Row, d.Length) * (1 + Wavers * Turn(0.6180339887498949));
        if (Free(d.Row, loud) is not { } v) { Heard?.Add((d.Row.Event, d.Who, d.At, clock, "dropped", loud, pitch, pan)); return null; }
        int side = Mathf.RoundToInt(Math.Clamp(pan, -1, 1) * Sides); var p = v.Player; p.Stream = d.Row.File; p.VolumeDb = v.Loud = loud; p.PitchScale = pitch; p.Bus = Channels[side + Sides]; p.Play(); (v.Row, v.Began, v.Ends, v.Fades, v.Tried) = (d.Row, _now, _now + (float)d.Row.File.GetLength() / pitch, -1, false);
        if (d.Who >= 0) _blows[(d.Row, d.Who)] = (v, clock, 1); Heard?.Add((d.Row.Event, d.Who, d.At, clock, "plays", loud, pitch, side * Aside / Sides)); return v;
    }
    static float Blow(int many) => Math.Min(MostBlow, 10 * MathF.Log10(many));
    static float Pitch(Row r, float length) => Mathf.Lerp(r.Small, r.Big, Math.Clamp(MathF.Log(Math.Max(1, length) / SmallShip) / MathF.Log(BigShip / SmallShip), 0, 1));

    /// <summary>A voice for it: a free one, or the one that is missed least, if that is less than the new one. Null: it is not heard.</summary>
    Voice Free(Row row, float loud)
    {
        Voice free = null, least = null, leastAlike = null; int alike = 0; foreach (var v in _voices)
        {
            if (v.Ends <= _now) { free ??= v; continue; } if (least == null || Less(v, least)) least = v; if (v.Row != row) continue; alike++; if (leastAlike == null || Less(v, leastAlike)) leastAlike = v;
        }
        if (alike < row.AtOnce && free != null) return free; var goes = alike >= row.AtOnce ? leastAlike : least; return goes.Row.Weight < row.Weight || goes.Row.Weight == row.Weight && Still(goes) <= loud ? goes : null;
        bool Less(Voice a, Voice b) => a.Row.Weight != b.Row.Weight ? a.Row.Weight < b.Row.Weight : Still(a) < Still(b);
        float Still(Voice v) => v.Loud - Dies * (_now - v.Began) / (v.Ends - v.Began);
    }

    // ---------------------------------------------------------------- the way to the loudspeakers

    // names of the engine are made once and kept: one thrown away for every shot is what the sudden deaths came from (tools/mend-godotsharp)
    static readonly StringName Bus = new("Space battle"); static readonly StringName[] Channels = Enumerable.Range(-Sides, 2 * Sides + 1).Select(s => new StringName($"Space battle {s:+0;-0;0}")).ToArray();
    /// <summary>One channel for the whole battle with a limiter at its end, and before it one for each place from left to right. They are made once and stay: nothing else in the game uses them.</summary>
    static void Wires()
    {
        if (AudioServer.GetBusIndex(Bus) >= 0) return; Make(Bus, "Master", new AudioEffectHardLimiter { CeilingDb = Ceiling });
        for (int s = -Sides; s <= Sides; s++) Make(Channels[s + Sides], Bus, new AudioEffectPanner { Pan = s * Aside / Sides });
        static void Make(StringName name, StringName to, AudioEffect does) { int i = AudioServer.BusCount; AudioServer.AddBus(); AudioServer.SetBusName(i, name); AudioServer.SetBusSend(i, to); AudioServer.AddBusEffect(i, does); }
    }

    public override void _Ready() { Wires(); for (int i = 0; i < Voices; i++) { var p = new AudioStreamPlayer(); AddChild(p); _voices[i] = new Voice { Player = p }; } }

    /// <summary>How much less one hears of something so many metres across away: nothing near the camera, <see cref="Farther"/> where the whole field is in the picture.</summary>
    public static float Loss(float across, float whole, bool outside) => Farther * Math.Clamp(MathF.Log(across / SpaceEye.Nearest) / MathF.Log(Math.Max(1.1f, whole / SpaceEye.Nearest)), 0, 1) + (outside ? Outside : 0);
}
