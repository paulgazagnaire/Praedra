using Praedra.Core.Clock;

namespace Praedra.Core.Economy;

// Events of the lane tolls, raised in slot 6.65. Day is the hook time T = K + 1, as the economy's other day-end events. The stop is named Stop,
// not System, so the fog's audience gives each event to its Side only (rule: m5-fog-and-hq §N8): the victim's events never tell the raider
// which links its enemy held (EnemyTollsHidden). rule: m6-lane-tolls §T-7 (Alerts and events).

/// <summary>A raider's cut started at <paramref name="Stop"/>: <paramref name="Links"/> (link keys) of <paramref name="Side"/> stopped paying. rule: m6-lane-tolls §T-7.</summary>
public sealed record TollsCut(int Index, int Day, Side Side, string Stop, ValueList<string> Links)
    : GameEvent(Index, Day, nameof(TollsCut));

/// <summary>The cut at <paramref name="Stop"/> ended (the raider left, was destroyed, or a guard or defence came): the links it cut are no longer cut. rule: m6-lane-tolls §T-7.</summary>
public sealed record TollsRestored(int Index, int Day, Side Side, string Stop, ValueList<string> Links)
    : GameEvent(Index, Day, nameof(TollsRestored));

/// <summary>For the raider's side (<paramref name="Side"/>): its fleet's cut at <paramref name="Stop"/> started (DEFAULT, so it knows the raid worked). rule: m6-lane-tolls §T-7.</summary>
public sealed record TollsCutByYou(int Index, int Day, Side Side, string Stop, Side Victim, ValueList<string> Links)
    : GameEvent(Index, Day, nameof(TollsCutByYou));
