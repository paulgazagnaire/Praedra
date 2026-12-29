using System.Globalization;
using System.Reflection;
using Praedra.Core.Data;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// The numbers and switches of the space battle, with the sheet's values as defaults. <c>data/design/space-battle.csv</c> (key, value, tag, source) holds
/// the same values with their tags; <see cref="Load"/> reads it and a test pins it to these defaults. rule: m7-space-battle §Numbers
/// </summary>
public sealed record SpaceParams
{
    public const string File = "space-battle.csv";

    /// <summary>The battle ends without a winner after this many ticks. Today. rule: m7-space-battle §1.6</summary>
    public int TickCap { get; init; } = 12000;

    /// <summary>Top speed = base + per sublight point, metres a second. Ship specs. rule: m7-space-battle §3</summary>
    public int SpeedBaseMps { get; init; } = 28;
    public int SpeedPerPointMps { get; init; } = 14;
    /// <summary>All ships, not the squadrons: top speed and with it the push, so the time to full speed stays; and how fast they turn. Paul, 2026-12-25. rule: m7-space-battle §3</summary>
    public int ShipSpeedPercent { get; init; } = 115;
    public int ShipTurnPercent { get; init; } = 120;
    /// <summary>Sight = base + per detection point, metres. Brief. rule: m7-space-battle §3</summary>
    public int SightBaseM { get; init; } = 2000;
    public int SightPerPointM { get; init; } = 100;

    /// <summary>Range numbers of the ship data to reach: heavy and pulse guns so many points for a kilometre, CIWS so many metres for a point. Brief (audit 3). rule: m7-space-battle §3</summary>
    public int ReachPointsPerKm { get; init; } = 15;
    public int ReachCiwsPerPointM { get; init; } = 100;

    /// <summary>The main engines light when the nose is this close to the way the ship must go. DEFAULT. rule: m7-space-battle §4.1</summary>
    public int LightUpDegrees { get; init; } = 30;
    /// <summary>The same close to a rock, tried when no other way is free. DEFAULT. rule: m7-space-battle §4.1, §7.4</summary>
    public int LightUpTightDegrees { get; init; } = 8;
    /// <summary>How far the brake jets may lean off straight back. Review. rule: m7-space-battle §4.2</summary>
    public int JetLeanDegrees { get; init; } = 45;
    /// <summary>In a bend, while the nose is not yet round, the ship slides on with at least this share of its top speed. Review 2. rule: m7-space-battle §4.2</summary>
    public int SlideFloorPercent { get; init; } = 12;
    /// <summary>Top speed astern, percent of top speed. Brief (M6). rule: m7-space-battle §4.5</summary>
    public int BackSpeedPercent { get; init; } = 50;
    /// <summary>A burn lasts at least this long, and so does the dark pause after it. Review. rule: m7-space-battle §4.9</summary>
    public int MinBurnTicks { get; init; } = 20;
    public int MinDarkTicks { get; init; } = 20;

    /// <summary>A swing builds up in this share of the quarter-turn time, and dies down in the same. DEFAULT (M4). rule: m7-space-battle §5.1</summary>
    public int SwingRampPercent { get; init; } = 15;

    /// <summary>Clear space of a ship, across. Brief (audit 4). rule: m7-space-battle §6.1</summary>
    public int ClearSpaceM { get; init; } = 1000;
    /// <summary>
    /// How far apart the middles of two ships lie where somebody chose the places: at the start, in a line, a column or a wedge, beside the friend an escort goes with, behind a stern; and how
    /// far apart two enemies always stay. The clear space, or half of both lengths together when that is more, so that nobody flies through the hull of a very long one however the two lie.
    /// rule: m7-space-battle §6.1
    /// </summary>
    internal long ClearMm(SpaceClass a, SpaceClass b) => Math.Max(ClearSpaceM * 1000L, (a.LengthMm + b.LengthMm) / 2);
    /// <summary>
    /// The box of a ship is its hull: one that is sent to a place shuts there for its friends only the room of its own hull, length by width, turned as it lies, and so much air. -1 = the clear
    /// space, all round. Paul, 2026-12-25. rule: m7-space-battle §6.1
    /// </summary>
    public int HullGapM { get; init; } = 40;
    /// <summary>The box of a hull, in hundredths of its true length and width: as big as the ship is drawn. Ships keep clear of it, shells, torpedoes and small guns strike it, and its own turrets fire from it. Paul, 2026-12-27: "It may have kept it's 100 size." rule: m7-space-battle §6.1 (orders 216, 217)</summary>
    public int BoxPercent { get; init; } = 65;
    /// <summary>
    /// So much air between the hull of a ship and a rock where a person puts it or sends it: it lies alongside, nearer than it could turn, and moves in and out straight on its jets. -1 = never nearer than
    /// it can turn, and at the start with the clear space round every friend. Paul, 2026-12-27. rule: m7-space-battle §6.2, §26.2 (order 216)
    /// </summary>
    public int BerthGapM { get; init; } = 40;
    /// <summary>Friends pass over and under one another: under way they keep only this far apart, or as far as their hulls side by side when that is less. -1 = the clear space. rule: m7-space-battle §6.1</summary>
    public int PassM { get; init; } = 300;
    /// <summary>How far apart the middles of two ships stay while one of them is under way, however they lie. rule: m7-space-battle §6.1</summary>
    internal long PassMm(SpaceClass a, SpaceClass b) => a.Side != b.Side || PassM < 0 ? ClearMm(a, b)
        : Math.Min(PassM * 1000L, HullGapM < 0 ? ClearMm(a, b) : (a.BoxWidthMm + b.BoxWidthMm) / 2 + HullGapM * 1000L);
    /// <summary>Room to a rock beyond half the ship's length. DEFAULT. rule: m7-space-battle §6.2</summary>
    public int RockMarginM { get; init; } = 50;
    /// <summary>A big ship passes over a stone that is shorter than so many hundredths of its own length, as it passes a friend; it does not lie down over it. 0 = round every rock. rule: m7-space-battle §6.2</summary>
    public int OverStonePercent { get; init; } = 20;
    /// <summary>For so long the hulls of two big friends may lie over one another in one go while they fly; they lay out their flights so, and nobody waits for it. -1: as long as they like. rule: m7-space-battle §6.1 (order 184)</summary>
    public int InsideTicks { get; init; } = 50;
    /// <summary>1 = big ships that get one order together pass every rock on the same side; 2 = only those that a person leads (<see cref="SpaceScene.Person"/>); 0 = each looks for its own way. rule: m7-space-battle §7.11 (order 146)</summary>
    public int OneSideOfRocks { get; init; } = 2;
    /// <summary>Big ships that hunt one enemy together come abreast, each at its own place beside the mark; off: all to the one mark. rule: m7-space-battle §35.2 (order 184)</summary>
    public bool HuntsAbreast { get; init; } = true;
    /// <summary>A small ship that a person sent at an enemy together with a big one covers against him again when the hunt had found nobody and he comes into sight; off: it stays a plain escort. rule: m7-space-battle §35.5 (QA-267)</summary>
    public bool CoversAgain { get; init; } = true;

    /// <summary>Of big ships that get their orders to go somewhere in the same tick, the smaller gives up its flight for the bigger one's only when that one has done looking; off: each time it finds a better way. rule: m7-space-battle §7.10</summary>
    public bool WaitsForItsChoice { get; init; } = true;

    /// <summary>The work on plans in one tick, in ticks flown ahead, the ships of one side together; the rest of a search goes on in the next tick. Admiral (33). rule: m7-space-battle §7.4</summary>
    public int PlanStepsPerTick { get; init; } = 6000;

    /// <summary>Two plans this close in time are equal: the shorter way wins. DEFAULT. rule: m7-space-battle §7.4</summary>
    public int TieTicksPercent { get; init; } = 3;
    /// <summary>Stern first must be this much sooner. DEFAULT. rule: m7-space-battle §7.4</summary>
    public int BackwardMarginPercent { get; init; } = 10;
    /// <summary>A seen enemy is taken to fly straight on this long, then to stand. DEFAULT. rule: m7-space-battle §7.5</summary>
    public int PredictTicks { get; init; } = 300;
    /// <summary>A ship that found no way, or was held back, tries again after this long. DEFAULT. rule: m7-space-battle §7.6</summary>
    public int RetryTicks { get; init; } = 20;
    /// <summary>A new plan when the target is this far from where the plan expected it. DEFAULT. rule: m7-space-battle §7.6</summary>
    public int ReplanTargetM { get; init; } = 200;
    /// <summary>A ship at rest lies this close to its point. DEFAULT. rule: m7-space-battle §7.7</summary>
    public int ArriveM { get; init; } = 25;
    /// <summary>A waypoint is passed this close. DEFAULT. rule: m7-space-battle §7.7</summary>
    public int WaypointM { get; init; } = 150;
    /// <summary>A long list of waypoints is planned up to the first one that is further away than this; and planned on when so much of the plan is left. rule: m7-space-battle §7.7</summary>
    public int StretchTicks { get; init; } = 3600;

    /// <summary>Good range keeps this share of the strong side's damage. Today. rule: m7-space-battle §10.2</summary>
    public int RangeSharePercent { get; init; } = 90;
    /// <summary>Bow on: holds at this share of good range, backs off inside the second one. DEFAULT. rule: m7-space-battle §10.3</summary>
    public int HoldPercent { get; init; } = 90;
    public int BackOffPercent { get; init; } = 55;
    /// <summary>Bow on: while the target is further than the second share of good range, the ship presses on at this share of top speed, nose on it. 0 = it holds its place. Admiral, Paul 2026-12-23. rule: m7-space-battle §10.3</summary>
    public int PressPercent { get; init; } = 40;
    public int PressToPercent { get; init; } = 75;
    /// <summary>Side on: passes the target at this share of good range. DEFAULT. rule: m7-space-battle §10.3</summary>
    public int PassPercent { get; init; } = 80;
    /// <summary>Side on: a way that passes nearer or further than this is not glided, the ship burns round. Admiral 2026-12-23. rule: m7-space-battle §10.3</summary>
    public int PassNearPercent { get; init; } = 65;
    public int PassFarPercent { get; init; } = 95;
    /// <summary>Side on: in the burn round the nose leaves the flank heading by at most this much. DEFAULT. rule: m7-space-battle §10.3</summary>
    public int RoundLeanDegrees { get; init; } = 30;
    /// <summary>Side on: the bend back to the other flank is flown at this share of top speed. DEFAULT, 30 or more. rule: m7-space-battle §10.3</summary>
    public int RoundBendPercent { get; init; } = 60;
    /// <summary>A free nose turns for an enemy within this share of the longest reach. DEFAULT. rule: m7-space-battle §10.4</summary>
    public int ThreatPercent { get; init; } = 125;
    /// <summary>A ship at rest turns once for an enemy ship within this distance that is well off its strong side; 0 = never. Admiral (129). rule: m7-space-battle §10.4</summary>
    public int WatchM { get; init; } = 12_000;
    /// <summary>A ship on an attack that neither closes in nor backs away, or whose nose is not on its target yet, keeps this share of its top speed along its nose. Admiral (42). rule: m7-space-battle §10.6</summary>
    public int WayPercent { get; init; } = 20;
    /// <summary>A big ship that attacks or escorts flies its turn as a curve at this share of its top speed where there is room, and turns nearly on the spot only where there is none; 0 = never. rule: m7-space-battle §10.6 (order 183)</summary>
    public int CurvePercent { get; init; } = 50;
    /// <summary>The same for a ship without a gun that hurts a shield, once its side has seen an enemy: heavy ships glide, small ships dart. Admiral (47). rule: m7-space-battle §10.7</summary>
    public int DartPercent { get; init; } = 60;
    /// <summary>A small ship that fights takes no flight on which it is slower than a tenth of its top speed for longer than so many ticks, and reckons with enemies that brake for it. 0: it stops and turns as others do. rule: m7-space-battle §10.7 (order 174)</summary>
    public int SmallStandTicks { get; init; } = 10;
    /// <summary>
    /// A small ship behind an armoured target flies round and round there: 100 = a circle, 150 = one and a half times as wide across the stern as deep; 0 = to and fro
    /// across the stern, bow first one way and stern first the other. Admiral (63). rule: m7-space-battle §10.10
    /// </summary>
    public int SternLoopPercent { get; init; } = 100;
    /// <summary>
    /// A small ship that goes for the stern of an armoured one with heavy or pulse guns comes in so many degrees beside the line of fire and changes sides; 0 = straight in. With <see cref="RealShells"/> off it always flies straight in.
    /// Admiral (order 165). rule: m7-space-battle §10.10
    /// </summary>
    public int SlantDegrees { get; init; } = 30;
    /// <summary>
    /// A ship that has only CIWS, sent at an armoured one, goes in when that one's shield is at or below this percent, and waits out of reach of its guns again from
    /// <see cref="WaitShieldPercent"/> on. 100: it never waits. rule: m7-space-battle §19.6
    /// </summary>
    public int GoInShieldPercent { get; init; } = 0;
    /// <summary>See <see cref="GoInShieldPercent"/>. Today: what the simple enemy's small ships do. rule: m7-space-battle §19.6</summary>
    public int WaitShieldPercent { get; init; } = 50;
    /// <summary>So far outside the longest reach of the target's guns it waits. rule: m7-space-battle §19.6</summary>
    public int WaitSpareM { get; init; } = 200;
    /// <summary>The raid: so far from its target a big ship runs out while the small ones are at the engines. rule: m7-space-battle §19.7</summary>
    public int RaidOutM { get; init; } = 3700;
    /// <summary>And comes back when the target's shield is back to this percent. rule: m7-space-battle §19.7</summary>
    public int RaidBackPercent { get; init; } = 33;
    /// <summary>The raid is given up when a big ship of it is below this percent of its hull and fewer than three engines are dead. rule: m7-space-battle §19.7</summary>
    public int RaidGiveUpPercent { get; init; } = 52;
    public int RaidEscortPercent { get; init; } = 0;
    /// <summary>The small raiders set out for the stern of their target when its shield is below this percent, and are there when it falls; 0 = they wait until it has fallen. rule: m7-space-battle §19.7 (a)</summary>
    public int RaidGoPercent { get; init; } = 50;
    /// <summary>With one small ship left the raid goes on as long as its big ship has at least this percent of its hull; above 100 = it is given up. rule: m7-space-battle §19.7 (d)</summary>
    public int RaidStayPercent { get; init; } = 70;
    /// <summary>The big raider leaves last: when a raid is given up it stays at its target until its small ships are away, or until it has less than this percent of its hull; above 100 = it runs with the others. rule: m7-space-battle §19.7 (e)</summary>
    public int RaidHoldPercent { get; init; } = 20;
    /// <summary>A small ship without a shield goes home alone below this percent of its hull. rule: m7-space-battle §19.7</summary>
    public int RaidLoneHullPercent { get; init; } = 60;
    /// <summary>A ship that has found no way under way for so long may turn on the spot, or lie still and let another pass. rule: m7-space-battle §10.6</summary>
    public int LieStillTicks { get; init; } = 600;
    /// <summary>A small ship that holds up a bigger friend clears its way for so long. Admiral (47). rule: m7-space-battle §10.8</summary>
    public int YieldTicks { get; init; } = 300;
    /// <summary>An attack on a target that was lost ends this long after the ship has reached the place where it was last seen. DEFAULT. rule: m7-space-battle §10.5</summary>
    public int LostTargetTicks { get; init; } = 300;
    /// <summary>An escort's place, from the friend's middle. DEFAULT. rule: m7-space-battle §8 (Escort)</summary>
    public int EscortM { get; init; } = 1500;
    /// <summary>With no enemy in sight an escort flies this far ahead of its friend's bow; several spread out to both sides, so many degrees apart. Admiral (42). rule: m7-space-battle §8 (Escort)</summary>
    public int EscortAheadM { get; init; } = 2000;
    /// <summary>So near its place lies to a friend with too little cover of its own: with the circle that a small ship flies round its place, the friend stays inside its CIWS. rule: m7-space-battle §8 (Escort), §14.16</summary>
    public int EscortCoverM { get; init; } = 1000;
    public int EscortSpreadDegrees { get; init; } = 40;
    /// <summary>It keeps its place for a fight until its side has seen no enemy for so long. Admiral (47). rule: m7-space-battle §8 (Escort)</summary>
    public int EscortKeepTicks { get; init; } = 300;

    /// <summary>Off: everybody sees everybody, for tests of flight alone. rule: m7-space-battle §13</summary>
    public bool Fog { get; init; } = true;
    /// <summary>A ship in gas sees this share of its range. Paul, brief (audit 10). rule: m7-space-battle §13.1</summary>
    public int GasSightPercent { get; init; } = 25;
    /// <summary>An attack flies round a cloud only when that way is no longer than so many percent of the way through it; 0 = however long it is. Admiral (order 234). rule: m7-space-battle §10.9</summary>
    public int RoundGasPercent { get; init; } = 110;
    /// <summary>A ship that fires, and one that is held back by a ship it does not see, is shown for this long after. Brief (audit 10); fire from anywhere: Admiral (42, ruling 3). rule: m7-space-battle §13.5, §6.5</summary>
    public int RevealTicks { get; init; } = 100;

    /// <summary>Off: nobody fires, for tests of flight alone. rule: m7-space-battle §11</summary>
    public bool Guns { get; init; } = true;
    /// <summary>All turns of a battery together, every reload, instead of one after another. Brief (G2). rule: m7-space-battle §11.8</summary>
    public bool VolleyFire { get; init; }
    /// <summary>A turret stays this long on its target before it fires. Brief (G1), screen lead. rule: m7-space-battle §11.5</summary>
    public int AimTicks { get; init; } = 15;
    public int AimTicksCiws { get; init; } = 5;
    /// <summary>A battery keeps its target at least this long. Today. rule: m7-space-battle §11.7</summary>
    public int KeepTargetTicks { get; init; } = 50;
    /// <summary>The target score counts the damage of so many seconds. Today. rule: m7-space-battle §11.7</summary>
    public int TargetHorizonS { get; init; } = 10;
    /// <summary>Heavy shells; pulse guns land in the tick they fire. Brief (G4). rule: m7-space-battle §12.4</summary>
    public int ShellSpeedMps { get; init; } = 1100;
    /// <summary>A miss passes this far off the bow or the stern. Brief (G8). rule: m7-space-battle §12.3</summary>
    public int MissMinM { get; init; } = 50;
    public int MissMaxM { get; init; } = 150;
    /// <summary>A heavy or pulse shell of a ship that has left the barrel belongs to nobody: it flies straight on and strikes the first thing on its way, whoever that is. Off: hit or miss is drawn when it is fired, and
    /// what hits belongs to its target, as until 26 December. Paul, order 162. rule: m7-space-battle §12.15</summary>
    public bool RealShells { get; init; } = true;
    /// <summary>One draw for a whole turn puts its aim so far to the left or right at most, in thousandths of a degree. rule: m7-space-battle §12.15</summary>
    public int AimErrorMilliDegrees { get; init; } = 1000;
    /// <summary>The same for a pulse turret: a light gun that sprays misses small things and still strikes big ones. rule: m7-space-battle §12.15</summary>
    public int PulseAimErrorMilliDegrees { get; init; } = 2000;
    /// <summary>A pulse turret swings after its target and is up to so many ticks of the target's flight behind or ahead of it when it fires (times <see cref="LeadErrorPercent"/>): whoever flies fast across it is hard to hit, although a pulse shell is there at once. rule: m7-space-battle §12.15</summary>
    public int PulseSwingTicks { get; init; } = 20;
    /// <summary>And one says by how much the gunner misjudges the target's speed, so many of 100 too much or too little at most: whoever lies still is easy to hit, whoever crosses fast is hard. rule: m7-space-battle §12.15</summary>
    public int LeadErrorPercent { get; init; } = 100;
    /// <summary>The gunner aims at the ship he sees: when it is drawn a third smaller than its class is long, he errs a third less, in the angle and in its speed. So as many shells strike as before the target became the drawn ship, big ships and
    /// small ones alike. Off: he errs as much as for the hull of the class, and small ships are struck a third less often, big ones as often as before. rule: m7-space-battle §12.15 (order 217)</summary>
    public bool ErrorByDrawnSize { get; init; } = true;
    /// <summary>And one for each of its shells. rule: m7-space-battle §12.15</summary>
    public int BarrelErrorMilliDegrees { get; init; } = 28;
    /// <summary>The barrels of a turret lie so far apart. rule: m7-space-battle §12.15</summary>
    public int BarrelGapM { get; init; } = 7;
    /// <summary>A shell flies so far, in hundredths of the reach of its gun. rule: m7-space-battle §12.15</summary>
    public int ShellFliesPercent { get; init; } = 150;
    /// <summary>Off: a shell flies through the ships of its own side and does nothing to them, and no turret waits for a friend. On: it ends at them, does nothing to them either, and turrets hold their fire (§11.9). Paul, order 169. rule: m7-space-battle §12.17</summary>
    public bool FriendsStopShells { get; init; } = false;
    /// <summary>A turret holds its fire while a hull of its own side and so much more lies between it and its aim. rule: m7-space-battle §11.9</summary>
    public int FriendRoomM { get; init; } = 40;
    /// <summary>So long it waits with its aim where it is, then it looks for another target. rule: m7-space-battle §11.9</summary>
    public int FriendWaitTicks { get; init; } = 20;
    /// <summary>A turret whose shell a rock would stop before it is where the turret aims does not fire: it takes the next target it can reach. Admiral. rule: m7-space-battle §11.10 (order 168)</summary>
    public bool HoldsBeforeRocks { get; init; } = true;
    /// <summary>All damage of guns, after deflection. Admiral, orders 149 and 192: time to think. 0 = nothing hurts anybody (tests). rule: m7-space-battle §12.6</summary>
    public int DamagePercent { get; init; } = 45;
    /// <summary>The same for the heavy and pulse shells of ships that fly straight on: they strike 75 of 100 times where the dice struck 67, so they do as much less each. rule: m7-space-battle §12.6, §12.15</summary>
    public int ShellDamagePercent { get; init; } = 39;
    /// <summary>The same for torpedoes: less than before, but not as much less as guns; a squadron strikes once and flies home. Admiral, order 192. rule: m7-space-battle §12.6</summary>
    public int TorpedoPercent { get; init; } = 85;
    /// <summary>And for the guns of a squadron at another one: a dogfight is over in half a minute. rule: m7-space-battle §12.6, §14.8</summary>
    public int DogfightPercent { get; init; } = 100;
    /// <summary>CIWS at a squadron never does less than this, percent: order 192 made battles longer, not bombers safer. rule: m7-space-battle §12.6 (order 192, T130)</summary>
    public int CiwsAtSquadronPercent { get; init; } = 60;
    /// <summary>CIWS of a ship that was told to escort shoots at torpedoes that fly at the ship it escorts, or at itself, before anything else. Off = they always get through. Admiral, order 201. rule: m7-space-battle §14.19</summary>
    public bool CiwsAtTorpedoes { get; init; } = true;
    /// <summary>One turn of CIWS takes a pair of torpedoes down in so many of 100. rule: m7-space-battle §14.19 (order 201)</summary>
    public int CiwsAtTorpedoPercent { get; init; } = 90;
    /// <summary>No CIWS strikes a torpedo farther off than this, however far it reaches at a ship: four Wasps, whose guns reach 2.5 km, stopped a whole wave. DEFAULT. rule: m7-space-battle §14.19 (2)</summary>
    public int CiwsAtTorpedoM { get; init; } = 1700;
    /// <summary>How much of a ship's lost hull its guns feel: 100 = half the hull, half the damage (Today); 0 = only broken guns fall silent. Admiral (36). rule: m7-space-battle §12.3</summary>
    public int HullWeakensFirePercent { get; init; } = 100;
    /// <summary>But no ship hits weaker than with this percent of its hull: else two that are nearly dead need minutes to end it. rule: m7-space-battle §12.3</summary>
    public int LeastFirePercent { get; init; } = 33;
    /// <summary>Shields come back when nothing has hit the ship for this long. Today, Review. rule: m7-space-battle §12.7</summary>
    public int ShieldPauseTicks { get; init; } = 50;
    public int ShieldPauseVolleyTicks { get; init; } = 200;
    /// <summary>One roll for a system each time this share of the full hull is lost. Review. rule: m7-space-battle §12.8</summary>
    public int SystemRollHullPercent { get; init; } = 16;
    /// <summary>CIWS does this share of its damage to the hull of a ship without armour. Paul's card, Admiral (61). rule: m7-space-battle §12.10</summary>
    public int CiwsThinPercent { get; init; } = 100;
    /// <summary>So many points of CIWS damage at the bare engines of an armoured ship are one engine hit. Paul's card, Admiral (61). rule: m7-space-battle §12.10</summary>
    public int EngineBitePoints { get; init; } = 100;
    /// <summary>A ship in its dock that is all that is left of its side gives up when an armed enemy has had it in reach for so long; 0 = never. Admiral (order 242). rule: m7-space-battle §31.8</summary>
    public int DockGivesUpTicks { get; init; } = 600;
    /// <summary>One side could not hurt any enemy for this long, and the other one could: it has lost; 0 = it fights to the last ship. Admiral (63). rule: m7-space-battle §15.3</summary>
    public int HelplessTicks { get; init; } = 150;
    /// <summary>... but not while a ship of that side has lost hull within so many ticks: whoever is being shot to pieces has not got away; 0 = at once. rule: m7-space-battle §15.3 (QA-238)</summary>
    public int ShotToEndTicks { get; init; } = 100;
    /// <summary>And no longer than this after it could hurt somebody last. rule: m7-space-battle §15.3 (QA-238)</summary>
    public int HelplessMostTicks { get; init; } = 900;
    /// <summary>A side is broken when less than this share is left of what it brought, and of what stands against it: whoever of it leaves is seen from everywhere, and the computer hides no more; 0 = never. Admiral (order 154). rule: m7-space-battle §19.10, §30.6</summary>
    public int BrokenPercent { get; init; } = 20;
    /// <summary>So near to the edge of the field, metres, a ship that retreats begins to count down. Admiral (67). rule: m7-space-battle §19.2</summary>
    public int EdgeM { get; init; } = 300;
    /// <summary>So long its jump drive counts down before it is gone. Brief. rule: m7-space-battle §19.2</summary>
    public int JumpTicks { get; init; } = 150;
    /// <summary>In the battle after a chase no hunted ship can jump for so long from the start: its drives are still hot. Admiral (board, 23:38). rule: m7-pursuit §C4</summary>
    public int HotDriveTicks { get; init; } = 1200;
    /// <summary>In a battle of the campaign nobody can jump for so long from the start, on either side, whoever leads it: a jump drive has to charge first, and that is when the other side can reach them. DEFAULT (Admiral 2026-12-26: "runs in the battle, with its jump drives still to be charged"). rule: m7-campaign-battles §Who runs</summary>
    public int ChargeTicks { get; init; } = 1200;
    /// <summary>In a fight about ships that must get away their drives shine from the order to leave on, as those of everybody do in a battle of the campaign (<see cref="SpaceScene.Charges"/>): who sends them off at once is seen from everywhere, only a rock hides them. The same for both sides. off = nobody knows of it until the count at the edge. Admiral (board, 2026-12-29). rule: m7-space-battle §31.7</summary>
    public bool GuardedShine { get; init; } = true;
    /// <summary>A hunted side that a computer leads runs in two parties: the places where they come to the edge lie so far apart, when the field has such places. 0 = all by the nearest edge. rule: m7-pursuit §C4b</summary>
    public int DoorsApartM { get; init; } = 4000;
    /// <summary>The hunters come out of the Deep behind the hunted, so much of the reach of their longest gun away that can hurt one of them. DEFAULT. rule: m7-pursuit §C3</summary>
    public int ChaseReachPercent { get; init; } = 100;
    /// <summary>The same with a ship of the size huge among the hunters: its salvo leaves nobody time to do anything. DEFAULT. rule: m7-pursuit §C3</summary>
    public int ChaseReachHugePercent { get; init; } = 125;
    /// <summary>And never nearer than this. DEFAULT. rule: m7-pursuit §C3</summary>
    public int ChaseStartM { get; init; } = 2500;
    /// <summary>So long the slowest big ship of those who come flies from the start until the first gun can hit something: how far apart two fleets start follows from it. rule: m7-space-battle §20.3</summary>
    public int StartFlyTicks { get; init; } = 700;
    /// <summary>Two fleets never start nearer to each other than this. rule: m7-space-battle §20.3</summary>
    public int StartLeastM { get; init; } = 7500;
    /// <summary>And with an Edict on the field never nearer than this. rule: m7-space-battle §20.3</summary>
    public int StartLeastHugeM { get; init; } = 16000;
    /// <summary>The crews of the hunters mend their engines on the way until at most so many hits are left; 4 = they mend nothing. DEFAULT. rule: m7-pursuit §C2</summary>
    public int ChaseEngineHits { get; init; } = 1;
    /// <summary>A chase in which two heads kill everybody who ran within this time is not shown: the card says at once what came of it. 0 = every chase is a battle. DEFAULT. rule: m7-pursuit §C11</summary>
    public int QuickChaseTicks { get; init; } = 400;
    /// <summary>In a battle about a place a big ship of the guard that is there stops the count. DEFAULT off: he has to destroy or drive out whoever stands there. rule: m7-space-battle §31.9</summary>
    public bool HoldGuardStops { get; init; }
    /// <summary>A field generator holds after so long. Admiral (77). rule: m7-space-battle §21.2</summary>
    public int FieldBuildTicks { get; init; } = 50;
    /// <summary>One that went on by itself stays on for so long after the last enemy seen to leave. DEFAULT. rule: m7-space-battle §21.2</summary>
    public int FieldStaysTicks { get; init; } = 300;
    /// <summary>When everybody who is left of a side runs along the edge under a field, and none of them has been hit for so long, the field holds them no longer. 0 = it holds for ever. DEFAULT (the Specials lead, the time of HidingTicks). rule: m7-space-battle §21.8</summary>
    public int FieldOutrunTicks { get; init; } = 900;
    /// <summary>A ship whose field runs is seen from this share of the distance. Admiral (77). rule: m7-space-battle §21.3</summary>
    public int FieldSightPercent { get; init; } = 150;
    /// <summary>So often the held side is told the direction anew. Today. rule: m7-space-battle §21.3</summary>
    public int FieldHintTicks { get; init; } = 100;
    /// <summary>A beam of this power or more holds a ship. Paul (2026-11-22). rule: m7-space-battle §22.1</summary>
    public int BeamMinPower { get; init; } = 6;
    /// <summary>From hull line to hull line, metres: so far it reaches; and one that holds lets go only beyond this share of that. Admiral (77), DEFAULT. rule: m7-space-battle §22.2, §22.5</summary>
    public int BeamReachM { get; init; } = 4500;
    /// <summary>The beam draws on the shield of its ship: it takes hold with at least this much of it, per cent, and lets go when the shield is down; 0 = it does without. rule: m7-space-battle §22.2, §22.5</summary>
    public int BeamShieldPercent { get; init; } = 10;
    public int BeamLetsGoPercent { get; init; } = 110;
    /// <summary>So long it takes to take hold. Admiral (77). rule: m7-space-battle §22.2</summary>
    public int BeamHoldTicks { get; init; } = 30;
    /// <summary>It drags its target so fast, metres a second, until it is so near, metres from hull line to hull line. Admiral (77). rule: m7-space-battle §22.3</summary>
    public int BeamDragMps { get; init; } = 30;
    public int BeamDragToM { get; init; } = 1000;
    /// <summary>
    /// A ship whose guns reach less far than the beam is held at arm's length: so many metres beyond its own reach, pulled or pushed there. 0 = everybody is dragged in. DEFAULT. rule: m7-space-battle §22.3
    /// </summary>
    public int BeamArmM { get; init; } = 250;
    /// <summary>A ship that attacks from behind and gets no nearer to the stern of its target for so long goes in from where it is. DEFAULT. rule: m7-space-battle §23.4</summary>
    public int BehindTicks { get; init; } = 300;
    /// <summary>A ship that keeps away gives way to every big enemy whose guns reach less far than its own, not only to its target, and its side's squadrons are eyes for it as ships are; false = as before. rule: m7-space-battle §23.2</summary>
    public bool KeepsFromAll { get; init; } = true;
    /// <summary>Burning engines show a ship from so much further off than it could be seen, per cent. Admiral. rule: m7-space-battle §24.1</summary>
    public int ContactPercent { get; init; } = 150;
    /// <summary>A contact is drawn no further than this from where the ship is. Admiral. rule: m7-space-battle §24.2</summary>
    public int ContactBlurM { get; init; } = 250;
    /// <summary>So long after its engines were seen last a contact is still taken to glide on. DEFAULT. rule: m7-space-battle §24.3</summary>
    public int ContactStaysTicks { get; init; } = 100;
    /// <summary>A Passive ship with dark engines is seen from so far, per cent of what is usual. Admiral. rule: m7-space-battle §24.5</summary>
    public int QuietPercent { get; init; } = 75;
    /// <summary>A hit or an attack order ends Passive: the ship is Defensive from then on. Admiral (order 93). rule: m7-space-battle §24.7</summary>
    public bool QuietEnds { get; init; } = true;
    /// <summary>Who is told to be Passive so soon after a hit means it: it holds its fire whatever hits it. DEFAULT. rule: m7-space-battle §24.7</summary>
    public int QuietMeantTicks { get; init; } = 300;
    /// <summary>So long nobody has fired in this battle and nobody sees or hears an enemy: the attackers' edge begins to move in. 0 = never. Admiral (77). rule: m7-space-battle §27.1</summary>
    public int HidingTicks { get; init; } = 900;
    /// <summary>So long the attackers have come no nearer and fought no bigger ship, whoever sees whom: their edge begins to move in, also after the first shot. 0 = never. DEFAULT (the Specials lead). rule: m7-space-battle §27.1</summary>
    public int IdleTicks { get; init; } = 1800;
    /// <summary>It moves so fast, metres a second. Admiral (77: 500 m every 10 seconds). rule: m7-space-battle §27.2</summary>
    public int FrontMps { get; init; } = 50;
    /// <summary>It begins so far outside the field: who hears of it has the time to get going. Admiral (2026-12-25). rule: m7-space-battle §27.2</summary>
    public int FrontOutsideM { get; init; } = 1500;
    /// <summary>All guns of a side hit harder by the leadership of its Admiral divided by this, per cent. Today: AdmiralFighterStep. rule: m7-space-battle §28.2</summary>
    public int AdmiralStep { get; init; } = 4;
    /// <summary>The Admirals of a fight that a player is offered bring the leadership of their record in the campaign, so their guns hit harder; off: they have a face and a name only. Admiral (79, 2026-12-25). rule: m7-space-battle §28.5</summary>
    public bool FightAdmirals { get; init; } = true;
    /// <summary>A formation flies at this share of the top speed of its slowest ship: what is left takes out small differences. DEFAULT. rule: m7-space-battle §25.3</summary>
    public int FormationPacePercent { get; init; } = 95;
    /// <summary>A target this many times as long as the ship itself, in hundredths, or longer, is too big. Admiral (77). rule: m7-space-battle §22.1</summary>
    public int BeamSizePercent { get; init; } = 200;
    /// <summary>A ship whose target or friend is gone goes on fighting by itself. Admiral (63). rule: m7-space-battle §9</summary>
    public bool FightsOn { get; init; } = true;
    /// <summary>A ship leaves a target that it took by itself, out of sight or small, for a better one in reach, once in so many ticks at most; 0: it never does. Admiral (order 147). rule: m7-space-battle §9</summary>
    public int TurnsTicks { get; init; } = 100;
    /// <summary>A ship lets go of an enemy that it took by itself when that one has been out of its reach for so many ticks and another one is in reach; 0: it never does. Admiral (order 231). rule: m7-space-battle §9</summary>
    public int LetsGoTicks { get; init; } = 30;
    /// <summary>And for so many ticks it does not choose that one again, unless it comes back into reach. Admiral (order 231). rule: m7-space-battle §9</summary>
    public int ShunsTicks { get; init; } = 100;
    /// <summary>Nobody could hurt anybody for this long: the battle ends without a winner. Today. rule: m7-space-battle §15.2</summary>
    public int NoFightTicks { get; init; } = 300;

    /// <summary>A squadron flies between this share of its top speed and all of it, and goes from the one to the other in so many ticks. Admiral (62 B3), DEFAULT. rule: m7-space-battle §14.2</summary>
    public int FighterLeastPercent { get; init; } = 50;
    public int FighterBurnTicks { get; init; } = 20;
    /// <summary>What a squadron keeps free to rocks, to hull lines and to the edge. DEFAULT. rule: m7-space-battle §14.2</summary>
    public int FighterRoomM { get; init; } = 100;
    /// <summary>They leave their carrier one after the other, so many ticks apart. Admiral (62 B4). rule: m7-space-battle §14.3</summary>
    public int LaunchGapTicks { get; init; } = 5;
    /// <summary>The hull a squadron gets back in a second aboard. Today. rule: m7-space-battle §14.3</summary>
    public int DockRepairPerSecond { get; init; } = 1;
    /// <summary>A squadron that docks without all its torpedoes takes on new ones, in so many ticks. Admiral (62 B8). rule: m7-space-battle §14.3</summary>
    public bool DockRearms { get; init; } = true;
    /// <summary>Under fire, or when they have been 30 s before their ship without getting in, squadrons come home on the side of it that lies away from the enemy; else, and with this off, over the bow. rule: m7-space-battle §14.3 (Recall)</summary>
    public bool HomeInTheLee { get; init; } = true;
    public int RearmTicks { get; init; } = 300;
    /// <summary>A squadron goes in when the shield of its target is no higher than this, per cent; 100 = it never waits. And turns back when it is higher than that again. rule: m7-space-battle §14.7</summary>
    public int WingGoInPercent { get; init; } = 10;
    public int WingTurnBackPercent { get; init; } = 50;
    /// <summary>Bombers wait on their deck until the shield of an enemy is no higher than this, per cent, then they start by themselves; 100 = they come out as soon as an enemy is seen. rule: m7-space-battle §14.17 (board order 148)</summary>
    public int BombersStartPercent { get; init; } = 10;
    /// <summary>With it: a bomber drops its first pair up to so many ticks of flight sooner than it has to, so that one that lines up late does not lose its run. rule: m7-space-battle §14.17</summary>
    public int TorpedoAimTicks { get; init; } = 25;
    /// <summary>So long after a ship is lost or gone the next one of its side comes out of the Deep, and with no enemy so near to it where there is a choice. rule: m7-space-battle §32</summary>
    public int ReliefTicks { get; init; } = 200;
    public int ReliefFarM { get; init; } = 3000;
    /// <summary>A ship whose guns all are CIWS, or that has none, needs so many CIWS guns that reach it, its own with them, for its shield to hold against squadrons; 0 = it always holds. rule: m7-space-battle §14.16</summary>
    public int CoverGuns { get; init; } = 4;
    /// <summary>Below this share of its hull a squadron breaks its attack off and goes home; 0 = only one without an order does. rule: m7-space-battle §14.6</summary>
    public int WingHomePercent { get; init; } = 50;
    /// <summary>The ring it flies round a place. DEFAULT. rule: m7-space-battle §14.5</summary>
    public int FighterRingM { get; init; } = 600;
    /// <summary>The ring it flies round a friend, and how near to that friend it goes for an enemy squadron. Admiral (62 B10). rule: m7-space-battle §14.6</summary>
    public int DefendRingM { get; init; } = 1000;
    public int DefendReachM { get; init; } = 2500;
    /// <summary>A squadron fires at what is so near to straight ahead. DEFAULT. rule: m7-space-battle §14.7</summary>
    public int FighterGunDegrees { get; init; } = 12;
    /// <summary>Torpedoes leave in pairs, so many ticks apart, the last one no nearer than this, and fly this fast: each is seen for 1.2 s at least. Admiral (62 B7), DEFAULT. rule: m7-space-battle §14.7</summary>
    public int TorpedoPairTicks { get; init; } = 2;
    public int TorpedoSpeedMps { get; init; } = 700;
    public int TorpedoLastM { get; init; } = 850;
    /// <summary>The rounds of CIWS and of a squadron's autocannons. Admiral (62 B12). rule: m7-space-battle §14.9</summary>
    public int CiwsSpeedMps { get; init; } = 1100;

    /// <summary>Reads the data file; every value must be there exactly once, with its tag.</summary>
    public static SpaceParams Load(string designDir)
    {
        var t = CsvTable.Load(Path.Combine(designDir, File));
        t.Require("key", "value", "tag", "source");
        var p = new SpaceParams();
        var props = Props();
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        for (int r = 0; r < t.RowCount; r++)
        {
            string key = t.Get(r, "key").Trim(), v = t.Get(r, "value").Trim();
            var prop = props.FirstOrDefault(x => x.Name == key) ?? throw new DataLoadException($"{t.Where(r)}: unknown key '{key}'.");
            if (!seen.Add(key)) throw new DataLoadException($"{t.Where(r)}: key '{key}' twice.");
            if (t.Get(r, "tag").Trim().Length == 0) throw new DataLoadException($"{t.Where(r)}: '{key}' has no tag.");
            object value = prop.PropertyType == typeof(bool)
                ? v switch { "on" => true, "off" => false, _ => throw new DataLoadException($"{t.Where(r)}: '{key}' must be on or off.") }
                : int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i
                : throw new DataLoadException($"{t.Where(r)}: '{key}' must be a whole number.");
            prop.SetValue(p, value);
        }
        foreach (var prop in props)
            if (!seen.Contains(prop.Name)) throw new DataLoadException($"{File}: no row for '{prop.Name}'.");
        if (p.EngineBitePoints < 1) throw new DataLoadException($"{File}: 'EngineBitePoints' must be above 0."); // every that many points are an engine hit. rule: m7-space-battle §12.10
        return p;
    }

    /// <summary>One number for all the values: two sets of rules with the same one are the same. rule: m7-space-battle §16.12</summary>
    internal ulong Mark
    {
        get
        {
            var m = new StateMark();
            foreach (var prop in Props()) m.Add(prop.GetValue(this) switch { bool on => on ? 1 : 0, int n => n, var other => throw new InvalidOperationException($"{prop.Name} is {other}: the number of the rules knows bool and int only") });
            return m.Value;
        }
    }

    internal static IReadOnlyList<PropertyInfo> Props() => typeof(SpaceParams).GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(x => x.CanWrite).OrderBy(x => x.Name, StringComparer.Ordinal).ToList();
}
