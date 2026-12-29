using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Rules = Praedra.Core.SpaceBattle;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// The picture while a battle is made ready: the place's painted chart, its name and its line, the player's fleet on the left, the enemy's on the right, each with its Admiral at the head, one thing a player can do at a time, and how far it is.
/// Whoever comes from the page before the battle sees its chart stay where it was. rule: 78-before-and-after-the-battle B
/// </summary>
public sealed partial class SpaceLoading : Control
{
    /// <summary>How far it is, 0 to 1, and for how many seconds it has been going on.</summary>
    public float Done, Now;
    /// <summary>The picture of the place is there. For our own check.</summary>
    public bool Drawn => _chart != null;
    /// <summary>The chart the page has painted, so that it need not be done twice.</summary>
    public static (SpacePage.Place Place, int Turn, float Points, Texture2D Of) Painted;

    const float Edge = 16, Each = 2.6f, Top = 110, HeadGap = 12, HeadRoom = 232; const int Long = 480, Big = 2; static readonly Color White = new("e6eaf6");
    string _title, _line, _cold = "", _lying = ""; SpaceChart.Hulk[] _hulks = []; Texture2D _sign; bool _chase, _hunts; int _side; Rules.SpaceGround _ground; SpacePage.Place _place; ImmutableArray<Rules.SpaceFleet> _fleets; Task<Sheet> _painting; Texture2D _chart; float _points; ShaderMaterial _shade; (string What, string How)[] _tips = []; int _tip = _nextTip; static int _nextTip; // each page goes on where the last one stopped
    readonly Head[] _heads = new Head[2];
    /// <summary>For the check: the Hand's head and the Collective's.</summary>
    public (Head Hand, Head Collective) Heads => (_heads[0], _heads[1]); public bool HasChart => _chart != null;
    /// <summary>For the check: the ships it shows on this side.</summary>
    public IEnumerable<string> Shows(int side) => (side == _side || Known == null ? _fleets[side] : Known).Ships.Select(s => s.Class);
    /// <summary>Who leads a fleet, where from, and what they say before the first shot; Name "": nobody.</summary>
    public readonly record struct Head(string Name, string Aboard, string Says);

    /// <summary>What he knows of the enemy before he comes there, nobody at all perhaps; null: he sees who comes. rule: m7-campaign-battles §What the card says</summary>
    public Rules.SpaceFleet Known;
    /// <summary>By side: the squadrons that come up from the planet, which belong to no ship; "": none. rule: m7-campaign-battles §Who stands where</summary>
    public string[] Without = ["", ""];
    /// <summary>What the fight is about, as space-fights.csv says it; "" = who holds the field.</summary>
    public string About = "";
    /// <summary>The player's own ships that wait in the Deep in this fight, the next one first: below the eight that start, in the quieter ink. rule: m7-space-battle §31.1, §32.1</summary>
    public ImmutableArray<Rules.FleetShip> ToCome = [];
    /// <summary>What helps in this fight, before the tips for all of them (the Admiral, 27 December, 14:26): data/design/space-fight-tips.csv; What null: nothing.</summary>
    public (string What, string How) Own;

    /// <summary>What the battle will be, as far as it is known before it is laid out. hulks: the old wrecks that lie there, left by so many battles.</summary>
    public static SpaceLoading Of(string design, string place, int side, ImmutableArray<Rules.SpaceFleet> fleets, Rules.SpaceData rules, Rules.SpaceLeaders leaders, (string Hand, string Collective) led, string line = null, string over = null, Rules.SpaceGround chase = null, bool hunts = false, Func<Rules.SpaceGround, Rules.SpaceGround> found = null, int lies = 0, SpaceChart.Hulk[] hulks = null, int battles = 1, Rules.SpaceFleet known = null, string cold = "")
    {
        var all = Rules.SpaceGround.All(design); var ground = all.FirstOrDefault(g => g.Id == place) ?? all.First(g => g.Id == SpaceMap.First); if (chase != null) ground = chase; else { ground = ground.Turned(lies, false); if (found != null) ground = found(ground); else if (!fleets.IsDefaultOrEmpty) ground = ground.For(fleets, rules); } var map = SpaceMap.Of(ground.Id); var look = SpacePage.Load(design).Of(ground.Id);
        var bar = new SpaceLoading { _title = map.Title, _line = line ?? (string.IsNullOrEmpty(over) || map.KeepsWorld ? "" : $"Over {over}. ") + (look.Words == "" ? map.Words : look.Words), _chase = chase != null, _hunts = hunts, _side = side, _ground = ground, _place = map.KeepsWorld ? look : look.Over(over), _fleets = fleets, Known = known, _hulks = hulks ?? [], _cold = cold, _lying = SpaceChart.Lying((hulks?.Length ?? 0) / 2, battles), _tips = SpaceHelp.Tips() }; if (!fleets.IsDefaultOrEmpty) for (int k = 0; k < 2; k++) bar._heads[k] = Leader(k); return bar;
        Head Leader(int of)
        {
            string name = of == 0 ? led.Hand : led.Collective; if (string.IsNullOrEmpty(name) || fleets[of].Ships.IsEmpty) return default; string ship = SpaceBefore.Flag(fleets[of], rules); string Says(Rules.AdmiralMoment now) => leaders[name]?.Says(now) ?? ""; // in the campaign somebody can lead ships who has no lines
            return chase == null ? new(name, $"Aboard the {ship}.", Says(Rules.AdmiralMoment.Before)) : hunts == (of == side) ? new(name, $"After {(of == side ? "them" : "you")} in the {ship}.", Says(Rules.AdmiralMoment.Hunts)) : new(name, $"On the run in the {ship}.", Says(Rules.AdmiralMoment.Retreat));
        }
    }

    /// <summary>What belongs to a fight of the list: its own tip, what it is about, and, where its own fleets are on the page, the player's ships that wait in the Deep. rule: m7-space-battle §31.1, §32.2</summary>
    public void Tells(string design, string fight, bool ownFleets)
    {
        var listed = Rules.SpaceFight.All(design).FirstOrDefault(f => f.Id == fight); Own = SpaceHelp.TipOf(design, fight); About = listed?.Task ?? ""; if (ownFleets && listed is { Later.IsEmpty: false }) ToCome = listed.Later[_side];
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.Nearest; _shade = new ShaderMaterial { Shader = GD.Load<Shader>("res://Scripts/Battle/Space/space_before.gdshader") };
        var under = new ColorRect { Material = _shade, MouseFilter = MouseFilterEnum.Ignore, ShowBehindParent = true }; AddChild(under); under.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); float per = Math.Max(0.5f, GetViewport().GetScreenTransform().Scale.X); _points = SpaceBefore.ChartOf(Size);
        if (_hulks.Length == 0 && Painted.Of != null && Painted.Place == _place && Painted.Turn == _ground.Turn && Math.Abs(Painted.Points - _points) < 1) _chart = Painted.Of;
        else { float fine = per / Math.Max(1, Mathf.RoundToInt(per)); int side = Mathf.CeilToInt(_points * SpaceBefore.Spread * fine), dot = Math.Max(1, Mathf.RoundToInt(2 * fine)); _painting = Task.Run(() => SpaceChart.Paint(_place, _ground, new Vector2I(side, side), Vector2.One * (side / 2f), _points / 2 * fine, dot, SpaceBefore.Spread - 1, _hulks)); }
    }

    public override void _Draw()
    {
        float per = Math.Max(0.5f, GetViewport().GetScreenTransform().Scale.X), mid = Size.X / 2; _shade.Put("page", Size); _shade.Put("dot", MathF.Max(1, MathF.Round(2 * per))); _shade.Put("per", per);
        _shade.Put("gas", new Vector3(_place.Ground.R, _place.Ground.G, _place.Ground.B)); _shade.Put("solid", new Vector3(_place.Solid.R, _place.Solid.G, _place.Solid.B));
        if (_painting is { IsCompleted: true } done) { _painting = null; if (done.IsFaulted) GD.PushWarning($"no chart: {done.Exception.InnerException?.Message}"); else _chart = done.Result.Texture(); }
        var at = SpaceBefore.ChartMidOf(Size); if (_chart != null)
        {
            var wide = _chart.GetSize() * Math.Max(1, Mathf.RoundToInt(per)) / per; int quarters = _hunts ? SpaceChart.Quarters(_ground.Sides[0].Heading) : 0;
            DrawSetTransform((at * per).Round() / per, -quarters * Mathf.Pi / 2); DrawTextureRect(_chart, new Rect2(((-wide / 2) * per).Round() / per, wide), false); DrawSetTransform(Vector2.Zero); // a hunter sees the place as in the battle: they run upwards. By quarters, so that its points stay points
            if (_chase) SpaceChart.Hunt(this, _ground, at, _points, quarters); else SpaceChart.Marks(this, _ground, at, _points, Rules.SpaceTask.Prize(About, _ground));
        }
        Middle(_title, mid, 8, White, 48); Middle(_line, mid, 62, Look.Text); if (_cold != "") Middle(_cold, mid, 82, Look.Text); int down = _cold == "" ? 0 : 20; if (_lying != "") { _sign ??= SpaceChart.Sign().Texture(); float all = _sign.GetWidth() + 10 + Wide(_lying), x = MathF.Round(mid - all / 2); DrawTextureRect(_sign, new Rect2(x, 85 + down, _sign.GetSize()), false); Put(_lying, x + _sign.GetWidth() + 10, 82 + down, Look.Text); } for (int k = 0; k < 2; k++) Fleet(k == 0 ? _side : 1 - _side, k == 0);
        if (_tips.Length > 0) { float turn = Now / Each; bool own = false; if (Own.What != null) { int round = (int)(turn / 4); float into = turn - round * 4; own = into < 2; turn = own ? into / 2 : round * 2 + into - 2; } /* what helps in this very fight comes first and stays twice as long, and it comes back after every two of the others: it was gone after 5 s of a minute (the critic) */ if (!own) _nextTip = _tip + (int)turn + 1; var (what, how) = own ? Own : _tips[(_tip + (int)turn) % _tips.Length]; float rest = turn - MathF.Floor(turn), alpha = Math.Clamp(Math.Min(rest, 1 - rest) * 8, 0, 1), wide = Wide(what) + 14 + Wide(how), x = mid - wide / 2; Put(what, x, Size.Y - 112, Look.Muted with { A = alpha }); Put(how, x + Wide(what) + 14, Size.Y - 112, White with { A = alpha }); }
        float left = MathF.Round(mid - Long / 2), low = Size.Y - 70; DrawRect(new Rect2(left, low, Long, 2), Look.Line); DrawRect(new Rect2(left, low, MathF.Round(Long * Math.Clamp(Done, 0, 1)), 2), Ui.You); Put("Making the battle ready", left, low + 10, Look.Muted);
        for (int i = 0; i < 5; i++) DrawRect(new Rect2(left + Long - 72 + i * 16, low + 17, 8, 8), new Color(Ui.You, 0.2f + 0.8f * MathF.Pow(0.5f + 0.5f * MathF.Sin(Now * 5 - i * 0.9f), 3))); // these move until the battle is there
    }

    /// <summary>One fleet as it stood on the page: the player's on the left, the enemy's on the right, with its bows towards him.</summary>
    void Fleet(int side, bool you)
    {
        if (_fleets.IsDefaultOrEmpty) return; var ink = you ? Ui.You : Ui.Enemy; string who = side == 0 ? "The Hand" : "The Collective"; float y = Top; if (_heads[side].Name is { Length: > 0 }) y = Leads(_heads[side], who, you, ink); else { Put(who, you ? Edge : Size.X - Edge - Wide(who, 32), y, ink, 32); y += 48; }
        int nth = 0; var fleet = you || Known == null ? _fleets[side] : Known; if (fleet.Ships.IsEmpty) { Put("Not seen yet.", Size.X - Edge - Wide("Not seen yet."), y, Look.Muted); return; }
        foreach (var ship in you ? fleet.Ships.AddRange(ToCome) : fleet.Ships)
        {
            bool waits = nth++ >= Rules.SpaceFleet.MostShips; if (waits && !you) break; // that more of them wait in the Deep nobody tells him; his own are there, in a quieter ink under a line of their own. rule: m7-space-battle §32.2
            if (waits && nth == Rules.SpaceFleet.MostShips + 1) { Put("Waiting in the Deep:", Edge + 42, y + 6, Look.Muted); y += 30; }
            var icon = SpaceIcons.Class(ship.Class, you ? "you" : "enemy"); float x = you ? Edge : Size.X - Edge - icon.GetWidth(); DrawTextureRect(icon, new Rect2(x, y + 4, you ? icon.GetWidth() : -icon.GetWidth(), icon.GetHeight()), false); Put(ship.Class, you ? Edge + 42 : Size.X - Edge - 42 - Wide(ship.Class), y, waits ? Look.Muted : Look.Text);
            if (ship.Squadrons.Length > 0) { string aboard = ship.Squadrons.Length == 1 ? "1 squadron" : $"{ship.Squadrons.Length} squadrons"; Put(aboard, you ? Edge + 150 : Size.X - Edge - 150 - Wide(aboard), y, Look.Muted); } y += 24;
        }
        if (Without[side] is { Length: > 0 } up && (you || Known == null)) Put(up, you ? Edge + 42 : Size.X - Edge - 42 - Wide(up), y + 6, Look.Muted); // in the quieter ink of the squadrons, below the ships as in the battle's own list
    }

    /// <summary>The Admiral at the head of the fleet, twice as large as on the page before, both looking into the picture, with the ship and one line; what comes below begins there. rule: 79-the-admiral-has-a-face 1</summary>
    float Leads(Head head, string who, bool you, Color ink)
    {
        const float wide = LeaderArt.W * Big, high = LeaderArt.H * Big; float x = you ? Edge : Size.X - Edge - wide, y = Top; var setting = _chase ? LeaderArt.Setting.ShipWindowMoving : LeaderArt.Setting.ShipWindow; if (LeaderArt.For(head.Name, setting) is { } face) DrawTextureRect(face, new Rect2(x, y, you ? wide : -wide, high), false);
        void Row(string text, float down, Color of, int size = 16) => Put(text, you ? x + wide + HeadGap : x - HeadGap - Wide(text, size), y + down, of, size);
        Row(who, -6, ink, 32); Row(head.Name, 34, White); Row(head.Aboard, 54, Look.Muted); float at = 82; foreach (string part in head.Says.Replace(". ", ".\n").Replace("? ", "?\n").Split('\n').SelectMany(s => SpaceCommand.Broken(s, HeadRoom))) { Row(part, at, Look.Text); at += 20; } /* a row for each sentence */ return y + Math.Max(high, at) + 14;
    }

    static Font Face => Ui.WinFace; static float Wide(string text, int size = 16) => Face.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
    void Put(string text, float x, float y, Color ink, int size = 16) => DrawString(Face, new Vector2(MathF.Round(x), MathF.Round(y + Face.GetAscent(size))), text, HorizontalAlignment.Left, -1, size, ink);
    void Middle(string text, float x, float y, Color ink, int size = 16) => Put(text, x - Wide(text, size) / 2, y, ink, size);
}
