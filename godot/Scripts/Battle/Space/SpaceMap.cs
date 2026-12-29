using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>
/// One place where a space battle can happen, for the eye (order 72 B). The rules read its ground from data/design/space-maps/ID.csv; this class says what it looks like. A new place is one file in Maps/ with one class:
/// <see cref="All"/> finds it by itself. Everything is worked out in code, everything is in metres, x to the right, y up, z towards a camera at 0 degrees (so the ground file's y is -z); the ships fly at height 0.
/// What stands at the height of the ships and is wider than 40 m belongs into <see cref="Bodies"/> and into the ground file (`--space-still x outlines=ID` writes it there); everything else lies at least 100 m below them.
/// All but <see cref="More"/> is asked beside the window, while the battle loads.
/// </summary>
public abstract class SpaceMap
{
    /// <summary>The place a battle has when nobody says another.</summary>
    public const string First = "shallows";
    /// <summary>The ground's file name: "rings".</summary>
    public abstract string Id { get; }
    /// <summary>"The Rings".</summary>
    public abstract string Title { get; }
    /// <summary>One plain line for the player, ten words at most: "Thick clouds hide whole fleets."</summary>
    public abstract string Words { get; }
    /// <summary>The two colours of its chart on the page before the battle: thick gas, and what is solid.</summary>
    public virtual Color ChartGas => new("#6f8f88"); public virtual Color ChartSolid => new("#a9a69c");
    /// <summary>Where the light comes from, how high, its colour and strength, and the weak light on the dark sides.</summary>
    public virtual SunLook Sun => new();
    /// <summary>The gas sheet and the veils under it; null: this place has none.</summary>
    public virtual GasLook Gas => new();
    /// <summary>Stars, far clouds, planets, moons, rings, suns.</summary>
    public virtual void Sky(SpaceSky sky) { }
    /// <summary>Everything solid at the height of the ships.</summary>
    public virtual IEnumerable<SpaceBody> Bodies() { yield break; }
    /// <summary>The thick clouds that hide ships, up to 8.</summary>
    public virtual IEnumerable<CloudLook> Clouds() { yield break; }
    /// <summary>The torn veils that tie them to one another and to the edge of the field, and their colours; they hide nothing.</summary>
    public virtual IEnumerable<VeilLook> Veils() { yield break; }
    public virtual VeilInk Veiled => null;
    /// <summary>How much of what lies deep under its thick clouds their shadow hides (0: it falls on their loose haze alone), and where the light stands that shines through it (units, as the sky was painted).</summary>
    public virtual (float Much, Vector3 Shines) Under => default;
    /// <summary>Stones, ice, dust, glints: below, at and above the ships.</summary>
    public virtual IEnumerable<StrewnLook> Strewn() { yield break; }

    /// <summary>Its bodies and what is strewn round them, as they stand in the narrow field.</summary>
    public sealed record Standing(SpaceBody[] Bodies, StrewnLook[] Strewn);
    readonly object _oneBuilt = new(); WeakReference<Standing> _built;
    /// <summary>The same, worked out once and kept as long as any place holds it (<see cref="SpacePlace.Built"/>): that is most of what one waits for before a battle, and the second battle in a place, the question whether it is still the same place
    /// and the lamps on the wrecks (More) ask for the very same ones. Two places can be worked out beside each other: nobody waits for the stones of the other one.</summary>
    public Standing AsBuilt { get { lock (_oneBuilt) { if (_built != null && _built.TryGetTarget(out var b)) return b; b = new(Bodies().ToArray(), Strewn().ToArray()); _built = new(b); return b; } } }
    /// <summary>Something huge in the sky stands before the sun: how much of it a spot at the height of the ships still gets (metres, 0 to 1). Ships, rocks and what lies under them go dark there, and the ships light their windows. Nothing: the sun is everywhere.</summary>
    public virtual Func<Vector3, float> Night(Basis sky) => null;
    /// <summary>A shadow like that, of a planet far away: only stones and thick clouds get darker in it (<see cref="SpaceBake.Dusk"/>), ships must stay to be seen. The place draws its ground itself and lays the same shadow there.</summary>
    public virtual Func<Vector3, float> Dusk(Basis sky) => null;
    /// <summary>What that shadow leaves of a stone's own colour, beside the sun it takes, and of the light that falls on it from all round. A stone turns dark where the ground under it does, and into the ground's own colour (Own; 1: nothing more), but one that turns its dark side to us keeps a shape (Sky) and is no hole.</summary>
    public virtual (Vector3 Own, Vector3 Sky) StonesAtNight => (Vector3.One, new(0.17f, 0.20f, 0.25f));
    /// <summary>The same for the thick clouds alone, where dust may lie darker in it than a stone that stops a ship and must be found.</summary>
    public virtual Func<Vector3, float> DuskOnClouds(Basis sky) => Dusk(sky);
    /// <summary>Sun, planet and ground belong to its rocks and clouds and do not go round with the player (<see cref="SpacePlace.Lies"/>): whoever comes from the other side sees them from the other side. For a place whose clouds are part of a ring: turned round, the ring would bend against them.</summary>
    public virtual bool Stands => false;
    /// <summary>Fine dust between the ships and a few flecks over them: 1 as in the first place, 0 none. Over a dark planet close below it reads as stars, so a place has to ask for it.</summary>
    public virtual float Dust => 0;
    /// <summary>A weak light on what is dead and lies in the shadow, and where it comes from in the sky as the player sees it: without it a wreck is black on black there.</summary>
    public virtual (Vector3 Ink, Vector3 From) Faint => default;
    /// <summary>A place without gas whose dust and pebbles make way for a hull (order 144): so many seconds after the stern of a ship 200 m wide has passed, its road is closed again. 0: ships leave the wake of the gas.</summary>
    public virtual float Furrow => 0;
    /// <summary>The small stones that hang high above the ships, before the thick clouds (order 107): their colour, and how many on a square kilometre. Nothing: there are none.</summary>
    public virtual (Vector3 Colour, float Dense)? High => null;
    /// <summary>The small stones are a third fewer and of all sizes, many very small and a few big ones. false: nearly all of one size, which reads as confetti from a camera near the ships.</summary>
    public virtual bool Mixed => false;
    /// <summary>How light the planet and what lies round it still are once the names are drawn, against the first look at the place: it is to be seen, but the fight comes first (Paul on Charter: "I just don't want it to be the main attraction").</summary>
    public virtual float Quieter => 1;
    /// <summary>The same for the ground one fights over and the stones in it, but only while the camera is high: there the ships are small, and white ice beside them was all one saw (The Ice Ring, played on 28 December). Close by it keeps its light. Who gives up how much: steps_back.gdshaderinc.</summary>
    public virtual float StepsBack => 1;
    /// <summary>How dead whatever was a ship once looks beside those that still fly, once these have their names (0 to 1; The Graveyard): it loses its paint and its lamps. What stands at the height of the ships keeps most of its light, for it is cover; what lies far below loses half of it, for it is none. Close by, where nobody mixes them up, the cover has most of its paint back.</summary>
    public virtual float DeadSteel => 0;
    /// <summary>A place that strews nothing gets the pebbles of the first place; false: not even those.</summary>
    public virtual bool Pebbles => true;
    /// <summary>What hangs behind this field belongs to the place and to no other system: Charter, the world the harvesters left. It never takes a system's planet.</summary>
    public virtual bool KeepsWorld => false;
    /// <summary>What becomes of its colours over a system's world (<see cref="SpaceDye"/>). Nothing: they stay as they are.</summary>
    public virtual Basis Dye(PlanetLook world) => Basis.Identity;
    /// <summary>The same for its chart on the page before the battle, which is one finished picture.</summary>
    public virtual Basis ChartDye(PlanetLook world) => Dye(world);
    /// <summary>How much more of that colour its clouds show where the sun falls on them, 0 to 1; the shade stays as it is.</summary>
    public virtual float Sunny(PlanetLook world) => 0;
    /// <summary>What only this place has. Asked once when the scene is built; <see cref="SpaceSeen.Each"/> comes with every picture.</summary>
    public virtual void More(Node3D root, SpaceSeen seen) { }
    /// <summary>The colour of what has fallen on its bodies from round about (BodyLook.Silt) at the system one fights at; null: as the body says.</summary>
    internal virtual Vector3? Silted(PlanetLook own) => null;
    /// <summary>The worn stones of the target pictures, with their finished skins: only the first place has them.</summary>
    public virtual IReadOnlyList<SpaceRocks.Rock> Rocks => [];

    static readonly Lazy<SpaceMap[]> _all = new(() => typeof(SpaceMap).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(SpaceMap)) && !t.IsAbstract).Select(t => (SpaceMap)Activator.CreateInstance(t)).OrderBy(m => m.Id, StringComparer.Ordinal).ToArray());
    /// <summary>Every place there is, sorted by id.</summary>
    public static IReadOnlyList<SpaceMap> All => _all.Value;
    public static SpaceMap Of(string id) => All.FirstOrDefault(m => m.Id == (id ?? First)) ?? throw new ArgumentException($"there is no place \"{id}\": it needs a class in Scripts/Battle/Space/Maps. Known: {string.Join(", ", All.Select(m => m.Id))}");

    /// <summary>In a wide field (22 km, for an Edict) the same place lies farther apart and its things are a little bigger (order 77 A).</summary>
    public const float WidePlaces = 22f / 15, WideSizes = 1.2f; // the rules' own numbers (SpaceGround)
}

/// <summary>The one sun of a place. The defaults are the target pictures'.</summary>
public sealed record SunLook
{
    /// <summary>The side it stands on, as on a compass: 0 is north (away from a camera at 0 degrees), 90 east.</summary>
    public float From { get; init; } = 323.1301f;
    /// <summary>Degrees above the field. Low light draws every shape: 12 to 35.</summary>
    public float Up { get; init; } = 20;
    /// <summary>As light (linear); near 1.</summary>
    public Vector3 Colour { get; init; } = new(1.0f, 0.965f, 0.90f);
    /// <summary>1: as in the first place.</summary>
    public float Strength { get; init; } = 1;
    /// <summary>The weak light on what the sun does not reach: from the open sky, and from the gas below.</summary>
    public Vector3 Above { get; init; } = new(0.08f, 0.108f, 0.12f); public Vector3 Below { get; init; } = new(0.056f, 0.136f, 0.116f);
    /// <summary>What a ground the sun lights throws back at the ships from below; rocks keep their dark sides. None unless a place names it: only over a wide bright ground a hull would be darker than all round it.</summary>
    public Vector3 Back { get; init; }
    /// <summary>A second weak light on rocks, from the side that lies away from the sun: the glow of a nebula, of an aurora. None unless a place names it.</summary>
    public Vector3 Fill { get; init; }
    /// <summary>From how high that light comes: 0.30 a little from above; less than 0 from below, where a lit world lies: then it draws the lower edge of a dark side and leaves the rest dark.</summary>
    public float FillUp { get; init; } = 0.30f;
    /// <summary>The same sun over a place that lies turned by so many degrees to the right (<see cref="SpacePlace.Lies"/>): it stands where the player sees it, whichever side he comes from.</summary>
    public SunLook Over(int lies) => lies == 0 ? this : this with { From = From - lies };
    /// <summary>Towards the sun.</summary>
    public Vector3 Way { get { float a = Mathf.DegToRad(From); return new Vector3(Mathf.Sin(a), Mathf.Tan(Mathf.DegToRad(Up)), -Mathf.Cos(a)).Normalized(); } }
}

/// <summary>The gas sheet of a place, 150 m below the ships, and the veils far below it. Colours are light (linear), as dark as space is: deep about 0.01, middle 0.04, bright 0.14.</summary>
public sealed record GasLook
{
    public Vector3 Deep { get; init; } = new(0.0050f, 0.0148f, 0.0140f); public Vector3 Middle { get; init; } = new(0.0170f, 0.0440f, 0.0375f); public Vector3 Bright { get; init; } = new(0.080f, 0.142f, 0.108f);
    /// <summary>How thick it lies where it lies: 1 as in the first place.</summary>
    public float Amount { get; init; } = 1;
    /// <summary>The share of the field where the sheet is open and one looks down past it, 0 to 1.</summary>
    public float Open { get; init; } = 0.33f;
    /// <summary>How big its banks and bays are: 1 is some 5 km from shore to shore.</summary>
    public float Banks { get; init; } = 1;
    /// <summary>How soft its shores are: 0.02 torn, 0.2 mist.</summary>
    public float Shore { get; init; } = 0.028f;
    /// <summary>How much light its shores catch: 0.3 as everywhere, 1 is a white line of surf.</summary>
    public float Surf { get; init; } = 0.30f;
    /// <summary>How far its two lower layers reach out under the shore, in heights of the banks: 0.009 as everywhere, 0.05 makes shelves some 300 m wide that go down in steps.</summary>
    public float Shoals { get; init; } = 0.009f;
    /// <summary>What is left of the light one layer farther down: 1 as everywhere, less and bluer for ground that sinks away under the shore.</summary>
    public Vector3 Sunk { get; init; } = Vector3.One;
    /// <summary>Where the place wants its gas or its open water (metres, a radius, and how much: 0.2 is surely gas in the middle, -0.2 surely open). The share that is <see cref="Open"/> stays what it is.</summary>
    public (float X, float Z, float R, float More)[] Shape { get; init; } = [];
    /// <summary>How far below the ships it lies, in metres. It takes the shadows of the ships: 150 to 400.</summary>
    public float Low { get; init; } = 150;
    /// <summary>The sun on it, the haze towards the sun, and how fast it gets darker away from the sun (per 45 m).</summary>
    public float Sunlight { get; init; } = 1.76f; public float Haze { get; init; } = 0.85f; public float Fade { get; init; } = 0.0038f;
    /// <summary>Another number, other banks and folds.</summary>
    public int Seed { get; init; }
    /// <summary>How fast it drifts: 1 as in the first place.</summary>
    public float Drift { get; init; } = 1;
    /// <summary>The two thin veils far below (2.5 and 8 km): how much of them, and their colour (null: the gas's middle colour).</summary>
    public float Veils { get; init; } = 0.6f; public Vector3? VeilColour { get; init; }
}

/// <summary>What a place's own pieces (<see cref="SpaceMap.More"/>) may look at while the battle runs.</summary>
public sealed class SpaceSeen
{
    public Camera3D Cam { get; init; }
    /// <summary>Seconds of the battle's clock: it stands still when the battle does.</summary>
    public float Now { get; internal set; }
    /// <summary>Metres across the picture in its middle, degrees round the field, the place it looks at.</summary>
    public float Across { get; internal set; } public float Turn { get; internal set; } public Vector3 Look { get; internal set; }
    public SunLook Sun { get; init; } public GasLook Gas { get; init; }
    /// <summary>What a place draws of its sky it draws for a player at 0 degrees; this lays it before whoever plays, however the place lies (<see cref="SpacePlace.Lies"/>). What belongs to the rocks and the field is not turned.</summary>
    public Basis Sky { get; init; } = Basis.Identity;
    /// <summary>The picture's size in pixels, and pixels in one of its dots (<see cref="SpaceDots"/>).</summary>
    public Vector2 Pixels { get; internal set; } = new(1920, 1080); public float Dot { get; internal set; } = 2;
    /// <summary>The field's radius in metres, and whether this is the wide field (<see cref="SpaceMap.WidePlaces"/>).</summary>
    public float Radius { get; init; } public bool Wide { get; init; }
    /// <summary>The system one fights at, for a place that draws its world itself and takes that world's colours from it (<see cref="SpaceHome.Tone"/>); null: just this place.</summary>
    internal PlanetLook Over { get; init; }
    /// <summary>Everything solid of the place, where it stands now.</summary>
    public System.Collections.Generic.IReadOnlyList<SpaceBody> Bodies { get; init; } = [];
    /// <summary>Before every picture.</summary>
    public event Action<SpaceSeen> Each;
    internal void Tell() => Each?.Invoke(this);
    internal readonly List<ShaderMaterial> Dressed = new(); internal Action<ShaderMaterial> Dresser;
    /// <summary>A material of this place gets everything the shared includes ask for, now and whenever it changes: sun, gas colours, the shadows of the bodies, the light of fire, the size of the dots, the drift.</summary>
    public T Dress<T>(T m) where T : ShaderMaterial { Dressed.Add(m); Dresser?.Invoke(m); return m; }
    internal SpaceBehind Small; internal readonly List<SpaceHalf> Skies = new();
    /// <summary>Layers of light that the rocks put on themselves (<see cref="SpaceDots.Lay"/>): the picture, how high its sheet lies and how much deeper a rock is wholly in it, metres.</summary>
    internal readonly List<(Texture2D Of, float At, float Feet)> Films = new();
    /// <summary>A world of the place's own that hides the stars behind it: its middle and radius in metres.</summary>
    internal Action<Vector3, float> Ball { get; init; }
    /// <summary>For everything that is drawn in dots and lies under the field: this node and all under it is worked out once per dot instead of once per pixel (<see cref="SpaceBehind"/>), a ninth of the work on a fine screen. Call it when its
    /// materials have their shaders (SpaceLook.Shader).</summary>
    public T Behind<T>(T node) where T : Node { Small.Take(node); return node; }
}
