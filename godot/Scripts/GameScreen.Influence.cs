using System.Collections.Generic;
using Godot;
using Praedra.Core.Influence;
using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

// Influence zones as your side knows them (rule: m6-influence-zones; fog as the sector colours: never from the other side's live state).
// Your own worlds count as they are; every other world counts as your last picture of it (holder and support), and a world never seen,
// destroyed or unpeopled projects nothing. Worked out once a day.
public partial class GameScreen
{
    /// <summary>Influence zones replace sectors (switch InfluenceZones): no sector tiles, names, window or S key; sectors stay in the data and
    /// the lore (Paul 2026-12-04).</summary>
    bool ZonesOn => S.Host.Settings.InfluenceZones;

    InfluenceMap _zoneMap;
    Side?[] _zoneHolder;
    List<ZoneSource> _zoneSources;
    int _zoneDay = -1;

    InfluenceMap KnownZones()
    {
        if (_zoneMap != null && _zoneDay == S.Game.Day) return _zoneMap;
        _zoneDay = S.Game.Day;
        int n = G.Systems.Count;
        _zoneHolder = new Side?[n];
        for (int i = 0; i < n; i++) _zoneHolder[i] = KnownHolder(i);
        _zoneMap = S.Host.Influence.Compute(S.Host.Influence.Params, i => _zoneHolder[i], KnownSupport);
        _zoneSources = new List<ZoneSource>();
        for (int i = 0; i < n; i++)
            if (_zoneMap.Radius[i] > 0 && _zoneHolder[i] is Side s) _zoneSources.Add(new ZoneSource(i, s, _zoneMap.Radius[i]));
        return _zoneMap;
    }

    /// <summary>Who holds a world, as you know it, for the zones: null when it projects nothing to your knowledge.</summary>
    Side? KnownHolder(int i)
    {
        string n = G.Systems[i].Name;
        if (S.IsDestroyed(n)) return null;
        if (S.OwnerOf(n) == Me) return S.Host.Economy.SlotsOf(n).Populated ? Me : null;
        var pic = S.Picture(n);
        if (pic?.Owner?.Value.Owner is not Side o || o == Me) return null;
        return pic.Status?.Value.Populated == true ? o : null;
    }

    /// <summary>A holder's support at a world, as you know it: the truth on your own worlds, else your last picture.</summary>
    int KnownSupport(int i, Side holder)
    {
        string n = G.Systems[i].Name;
        if (S.OwnerOf(n) == Me) return S.Host.Economy.SupportOf(n, holder);
        int cs = S.Picture(n)?.Owner?.Value.CollectiveSupport ?? 50;
        return holder == Side.Collective ? cs : 100 - cs;
    }

    /// <summary>Help text for games with influence zones: the sector window's click and key are off there, and the zones get one line.</summary>
    static string NoSectorWords(string words) => words
        .Replace("Click a sector for its window (S); ", "Tinted areas are zones: they grow out of loyal worlds, and a neutral world inside one slowly comes over to that side. ")
        .Replace(" · S sector", "");

    /// <summary>A zone in the map legend, as the map draws it: a one-pixel edge, a denser band of dots inside it, then the even fill
    /// (InfluenceZones.gdshader, one art pixel per layout pixel as the spheres).</summary>
    static Control ZoneSwatch(Color c)
    {
        const int W = 18, H = 14;
        var img = Image.CreateEmpty(W, H, false, Image.Format.Rgba8);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int d = System.Math.Min(System.Math.Min(x, W - 1 - x), System.Math.Min(y, H - 1 - y));   // dots in from the edge
                bool lit = d == 0 || (d == 1 ? (x + y) % 2 == 0 : x % 2 == 0 && y % 2 == 0);
                if (lit) img.SetPixel(x, y, new Color(c, d == 0 ? 0.8f : 0.4f));
            }
        return new TextureRect { Texture = ImageTexture.CreateFromImage(img), TextureFilter = CanvasItem.TextureFilterEnum.Nearest, MouseFilter = Control.MouseFilterEnum.Ignore,
            StretchMode = TextureRect.StretchModeEnum.KeepCentered };
    }

    /// <summary>A system's place in the zones as you know them, for the small capitals over its name where the sector used to be: the map
    /// tells it by colour alone, the words say it for every eye.</summary>
    string ZoneWords(int i)
    {
        var m = KnownZones();
        if (m.Contested[i]) return "Contested";
        return m.Zone[i] is not Side z ? "Outside the zones" : z == Me ? "Your zone" : "Enemy zone";
    }

    /// <summary>Playtest: the zones as your side knows them, and the worlds that project in them.</summary>
    internal InfluenceMap KnownZoneMap => KnownZones();
    internal IReadOnlyList<ZoneSource> KnownZoneSources => ZoneSources();

    /// <summary>The worlds that project, as you know them: the same list object all day, so the map rebuilds its field only when it changes.</summary>
    IReadOnlyList<ZoneSource> ZoneSources()
    {
        KnownZones();
        return _zoneSources;
    }
}
