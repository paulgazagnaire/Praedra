using Praedra.Core.Clock;

namespace Praedra.Core.Economy;

/// <summary>
/// An economy object: a facility, ship, fighter squadron, regiment or special force that counts for maintenance and can be
/// scrapped. Facilities have no side of their own: they belong to whoever controls their system (m2-mines-refineries-pools
/// §Side change). A facility that is not Completed is queued or in delivery: it counts for load and reserves its slot on
/// <see cref="System"/> (its destination) but is not installed. rule: m2-maintenance §Load (Existing); m2-slots-and-resources
/// §Occupied slots.
///
/// This list is the one registry of every ship, squadron, regiment and special force (m3-ships-and-fighters §The ship object): a fleet
/// holds object ids (<see cref="Fleets.Fleet.Ships"/>), so a fleet's ships count for load and can be autoscrapped like any object.
/// Place of a non-facility object: a fleet member (capital ship, <see cref="System"/> null); a squadron or regiment on a system
/// (<see cref="System"/> set, <see cref="AboardShip"/> 0) or aboard a ship (<see cref="AboardShip"/> set, <see cref="System"/> null).
/// </summary>
public sealed class EconObject
{
    public int Id { get; set; }
    public ObjectCategory Category { get => _category; set { if (_category == value) return; _category = value; Index?.Changed(); } }
    private ObjectCategory _category;
    /// <summary>Class name as in the costs file ("Mine", "Mandate", ...).</summary>
    public string Class { get => _class; set { if (_class == value) return; _class = value; Index?.Changed(); } }
    private string _class = "";
    /// <summary>Owner of a non-facility object. Null for facilities (owner = owner of <see cref="System"/>).</summary>
    public Side? Side { get => _side; set { if (_side == value) return; _side = value; Index?.Changed(); } }
    private Side? _side;
    /// <summary>Facility: the system it stands on or will stand on. Regiments and special forces: where they are.</summary>
    public string? System
    {
        get => _system;
        set { if (_system == value) return; string? from = _system; _system = value; Index?.Moved(this, from); }
    }
    private string? _system;
    /// <summary>The registry index this object is filed in (derived, never saved; see <see cref="ObjectIndex"/>). The setters of the fields
    /// that say where an object is and what it is (Category, Class, Side, System, Completed, AboardShip) tell it.</summary>
    internal ObjectIndex? Index;
    public bool Completed { get => _completed; set { if (_completed == value) return; _completed = value; Index?.Changed(); } }
    private bool _completed;
    // ---- carrying (m3-fleets §Carrying rules)
    /// <summary>Squadron or regiment: the id of the capital ship it rides on; 0 = not aboard (it is on <see cref="System"/> or in a squadron-only fleet).</summary>
    public int AboardShip { get => _aboardShip; set { if (_aboardShip == value) return; int from = _aboardShip; _aboardShip = value; Index?.Boarded(this, from); } }
    private int _aboardShip;
    // ---- ship state (m3-ships-and-fighters §Damaged state). Capital ships only; no M3 rule changes them except DebugSetDamage.
    /// <summary>Current hull, 0 to the class maximum; starts at the maximum. 0 for everything that is not a capital ship.</summary>
    public int Hull { get; set; }
    /// <summary>Six damage counters 0 to 15 (shield generator, weapons, Hold beam, sub-light, hyperdrive, damage control); null for non-ships.</summary>
    public List<int>? Hits { get; set; }
    /// <summary>
    /// Squadron: craft lost in Classic battles and not yet repaired (it fights with squadron_size - this, at least 1). Saved and hashed; left out of
    /// the saved form while 0. rule: m4-battle-classic §10; m4-retreat-damage-repair §4, §5.
    /// </summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int CraftLost { get; set; }
    /// <summary>
    /// Strategic repair timer: 0 = not running; 1 = running at the 30-day period, 2 = at the FastRepair period. Saved and hashed (left out while 0).
    /// rule: m4-retreat-damage-repair §5.
    /// </summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int RepairMode { get; set; }
    /// <summary>Hook time of the next repair turn while <see cref="RepairMode"/> is not 0. rule: m4-retreat-damage-repair §5.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int RepairDue { get; set; }
    // ---- mine and refinery cycle (m2-mines-refineries-pools)
    /// <summary>True once its first cycle has been started (the first-cycle roll is spent).</summary>
    public bool FirstDone { get; set; }
    /// <summary>Hook time at which the running cycle ends; 0 = no running cycle.</summary>
    public int Due { get; set; }
    /// <summary>A refinery waiting in its side's raw line.</summary>
    public bool InLine { get; set; }
    /// <summary>A unit in training the side's advisor ordered: it may be redirected; cleared when it is finished. Omitted from the save while false. rule: m2-construction §Redirect training.</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ByAdvisor { get; set; }
    // ---- the Classic processing state (B5b §1-3). Omitted from the save while default.
    /// <summary>
    /// Mine or refinery: the side it is working for (WAITING or PROCESSING); null = IDLE (stopped: not completed, neutral system, or suspended by
    /// a blockade or an uprising). A change of this value is a stop (cycle abandoned, no point; paused instead under MineStopMode Pause, see PausedFor) and, when active again, a restart on a startup
    /// cycle. rule: m2-mines-refineries-pools §Blockade and uprising, §Side change (B5b §1, §3).
    /// </summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Side? WorkSide { get; set; }
    /// <summary>
    /// Mine or refinery, IDLE because suspended: the side whose running cycle is paused (its <see cref="Due"/> moves on one day per suspended day);
    /// null = none. Resumed when the facility works for that side again, dropped otherwise. Omitted from the save while null.
    /// rule: m2-mines-refineries-pools §Blockade and uprising (Blockade pause, 2026-10-18; Paul's economy/02 blockade rule is the DEFAULT, Classic is the switch).
    /// </summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Side? PausedFor { get; set; }
    /// <summary>The next cycle is a startup cycle (rand(0..d) + d / 2); set on every restart from IDLE, cleared when a cycle pays. rule: §First cycle (B5b §2).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Startup { get; set; }
    /// <summary>Mine or refinery: its dealt share of the side's load (0 to 50), dealt incrementally. rule: m2-mines-refineries-pools §Load share dealing (B5b §3).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Share { get; set; }
    /// <summary>Picked by the autoscrap while in transit: scrapped when it arrives. rule: m2-maintenance §Overdraft and autoscrap step 3 (B5b §6).</summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool ScrapPending { get; set; }
    /// <summary>
    /// Display name of a capital ship ("Dodger 1"), given at setup; null = none (shown by class). Display only, never read by a rule.
    /// Omitted from the save while null, so saves and hashes of games that name nothing are unchanged. rule: m5-setup-and-victory §P7 Names (B4 §12).
    /// </summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }
}

/// <summary>A system's slot values when they differ from the data file (incidents, rolled starts, test setups).</summary>
public sealed class SlotState
{
    public int Energy { get; set; }
    public int Raw { get; set; }
    public bool Populated { get; set; } = true;
}

/// <summary>One side's pools, raw line and autoscrap timer. rule: m2-mines-refineries-pools §Pools; m2-maintenance §Overdraft.</summary>
public sealed class SidePool
{
    public int Raw { get; set; }
    public int Refined { get; set; }
    /// <summary>Hook time of the next autoscrap firing; 0 = not armed (Armed timer: armed when an overdraft starts, B5b §6; FreeRunning: first due at the scrap period).</summary>
    public int ScrapDue { get; set; }
    /// <summary>Refineries waiting for raw, first in first out (facility ids).</summary>
    public List<int> RawLine { get; set; } = new();

    internal void CopyFrom(SidePool o) { Raw = o.Raw; Refined = o.Refined; ScrapDue = o.ScrapDue; RawLine = new List<int>(o.RawLine); }
}

/// <summary>All economy state. Sorted collections only, so the saved and hashed form is canonical.</summary>
public sealed class EconomyState
{
    /// <summary>The id the next object gets. DEFAULT: ids start at 1 (no sheet says).</summary>
    public int NextObjectId { get; set; } = 1;
    public SortedDictionary<int, EconObject> Objects { get; init; } = new();
    /// <summary>Objects by system (derived from <see cref="Objects"/>, never saved or hashed; QA senior QS-1).</summary>
    internal ObjectIndex Index => _index ??= new ObjectIndex(this);
    private ObjectIndex? _index;
    /// <summary>Slot values that differ from the file, by system name.</summary>
    public SortedDictionary<string, SlotState> Slots { get; init; } = new(StringComparer.Ordinal);
    /// <summary>
    /// Collective support per system, 0..100 (Hand support = 100 - this). Systems not listed use the default. Read-only for
    /// the economy; the support package drives it. rule: m2-popular-support §What it stores.
    /// </summary>
    public SortedDictionary<string, int> CollectiveSupport { get; init; } = new(StringComparer.Ordinal);
    public SidePool Hand { get; init; } = new();
    public SidePool Collective { get; init; } = new();
    /// <summary>Hook time the resource incident timer fires; 0 = not armed.</summary>
    public int ResourceDue { get; set; }
    /// <summary>Hook time the disaster timer fires; 0 = not armed.</summary>
    public int DisasterDue { get; set; }

    /// <summary>
    /// Lane tolls: toll room, high-water mark and raid timers per side. Null until slot 6.65 first runs with LaneTolls on, and left out of the save
    /// while null, so a game without tolls (Classic, an old save) saves and hashes as before. rule: m6-lane-tolls §T-5, §T-6.
    /// </summary>
    [global::System.Text.Json.Serialization.JsonIgnore(Condition = global::System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public TollState? Tolls { get; set; }

    public SidePool Pool(Side s) => s == Side.Hand ? Hand : Collective;

    internal void CopyFrom(EconomyState o)
    {
        NextObjectId = o.NextObjectId;
        foreach (var kv in o.Objects) Objects[kv.Key] = kv.Value; // shares the objects: only Load calls this, on a state it then drops
        Index.Invalidate();
        foreach (var kv in o.Slots) Slots[kv.Key] = kv.Value;
        foreach (var kv in o.CollectiveSupport) CollectiveSupport[kv.Key] = kv.Value;
        Hand.CopyFrom(o.Hand);
        Collective.CopyFrom(o.Collective);
        ResourceDue = o.ResourceDue;
        DisasterDue = o.DisasterDue;
        if (o.Tolls != null) { Tolls = new TollState(); Tolls.CopyFrom(o.Tolls); } // ordinal timers again after a load
        else Tolls = null; // a state from before the first toll day has none (Ponytail on #503)
    }
}
