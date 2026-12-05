using Praedra.Core.Clock;

namespace Praedra.Core.Fog;

// Events of the fog of war and the Hearth. Day is the hook time T = K + 1 (the day the Step produces), except HqDeparted (step 2, Day K,
// like FleetDeparted). rule: m5-fog-and-hq §F8 (slots), §N8 (audience).

/// <summary>How a picture was written. rule: m5-fog-and-hq §F2 (the reveal kinds).</summary>
public enum RevealKind { Setup, FullCopy, Presence, Recon, Engagement, LossNotice, HeartlandReport, Destroyed, OwnLive, HearthTip, NearbyFleets }

/// <summary>Order: move the Hearth to a system. Collective only. Checked in step 1. rule: m5-fog-and-hq §F6.</summary>
public sealed record MoveHqOrder(long Sequence, Side Side, string Destination) : Order(Sequence, Side);

/// <summary>The rejection reasons of MoveHq that the shared list lacks. rule: m5-fog-and-hq §F6 (table, checked in this order).</summary>
public static class HqRejectReason
{
    public const string NotCollective = "NotCollective";
    public const string NoHq = "NoHq";
    public const string NotHeld = "NotHeld";
    public const string Pinned = "Pinned";
    public const string NoFunds = "NoFunds";
}

/// <summary>A side's picture of a system became explored. Audience: that side. rule: §F8 slots 3.1 and 5.4.</summary>
public sealed record SystemExplored(int Index, int Day, Side Viewer, string System, RevealKind How) : GameEvent(Index, Day, nameof(SystemExplored));

/// <summary>A write of group B showed a different holder than the side's picture held. Audience: that side. rule: §F8 slot 5.4.</summary>
public sealed record OwnerChangeSeen(int Index, int Day, Side Viewer, string System, Side? Was, Side? Now) : GameEvent(Index, Day, nameof(OwnerChangeSeen));

/// <summary>A side saw one fleet of the other side at a system (class counts, no fleet id). Audience: the viewer. rule: §F8 slot 3.1, §N3.</summary>
public sealed record FleetSighted(int Index, int Day, Side Viewer, string System, Side FleetSide, string Detail) : GameEvent(Index, Day, nameof(FleetSighted));

/// <summary>
/// A Sensor Station of the Viewer at System warns that a fleet of FleetSide will reach System on ReachDay (within SensorWarningDays):
/// system, side, size class and expected day only (no fleet id, ship classes or origin). Audience: the Viewer (the station's owner).
/// rule: §N4, §F8 slot 3.1.
/// </summary>
public sealed record SensorReport(int Index, int Day, Side Viewer, string System, Side FleetSide, SensorSize Size, int ReachDay) : GameEvent(Index, Day, nameof(SensorReport));

/// <summary>A side received an "HQ is in this sector" clue. Audience: that side. rule: §N6 (SectorSuspicion).</summary>
public sealed record HqSectorClueGiven(int Index, int Day, Side Viewer, string Sector, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] int Radius = 0) : GameEvent(Index, Day, nameof(HqSectorClueGiven));

/// <summary>A spy's success also told the side where the Hearth stands (the Hearth tip). Audience: that side only. rule: §N6a.</summary>
public sealed record HearthTipGiven(int Index, int Day, Side Viewer, string System) : GameEvent(Index, Day, nameof(HearthTipGiven));

/// <summary>A spy's success saw a leader of the other side travelling alone to System, where he will stand on ReachDay. Audience: the spy's side only. rule: §N6d.</summary>
public sealed record LeaderInboundSeen(int Index, int Day, Side Viewer, int Character, string System, int ReachDay) : GameEvent(Index, Day, nameof(LeaderInboundSeen));

/// <summary>The viewer's guards at System saw a team of the other side leave for it; its members and decoys (id order) will stand there on ReachDay. Audience: the viewer only. rule: §N6e.</summary>
public sealed record TeamInboundSpotted(int Index, int Day, Side Viewer, string System, int ReachDay, ValueList<int> Characters) : GameEvent(Index, Day, nameof(TeamInboundSpotted));

/// <summary>A group C write showed the other side building a harvester at the system, where the picture did not show one. Audience: that side. rule: §N6b.</summary>
public sealed record HarvesterQueuedSeen(int Index, int Day, Side Viewer, string System) : GameEvent(Index, Day, nameof(HarvesterQueuedSeen));

/// <summary>An agent of the other side was detected (from m5-missions' MissionDetected). Audience: the defender. rule: §N7 3.</summary>
public sealed record AgentDetected(int Index, int Day, Side Viewer, string System, Side AgentSide) : GameEvent(Index, Day, nameof(AgentDetected));

/// <summary>Step 2: the HQ left. Audience: Collective only. rule: §F6 Acceptance 3, §N8.</summary>
public sealed record HqDeparted(int Index, int Day, string From, ValueList<string> Path, int TotalTicks, int ArrivalDay) : GameEvent(Index, Day, nameof(HqDeparted));

/// <summary>Step 3: the HQ arrived. Audience: Collective only. rule: §F6 Arrival, §N8.</summary>
public sealed record HqArrived(int Index, int Day, string System, string Sector) : GameEvent(Index, Day, nameof(HqArrived));

/// <summary>The HQ was destroyed. Audience: both sides. Causes: Captured (or the capture cause name), DestinationLost, SystemDestroyed. rule: §F7.</summary>
public sealed record HqDestroyed(int Index, int Day, string Cause, string System) : GameEvent(Index, Day, nameof(HqDestroyed));
