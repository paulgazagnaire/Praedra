using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Characters;
using Praedra.Core.Economy;
using Praedra.Core.Fleets;
using Praedra.Core.Missions;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer;

/// <summary>
/// The Mission window (Paul 2026-12-20: "I don't like how the missions are launched"): it opens when a leader or a special force is sent on a
/// mission, and replaces the planner that lived in Sibyl's panel (her Missions tab keeps only the missions under way). From the top: the mission
/// type as a plain dropdown ("for now", Paul) with a one-line explanation and the skill it needs, the target, then two tabs, Team and Decoys
/// (Classic's decoys, with what they are in plain words), and at the foot the odds as a word and a range (Paul: "Word with a range") and Send.
/// Wireframe: https://claude.ai/artifact/MpqGT6r3FsLZrnPGXLdXof. The core still judges the order when the clock moves (rule: m5-missions §Orders).
/// </summary>
public partial class GameScreen
{
    /// <summary>The planner's choices changed: rebuild the window soon.</summary>
    void PlanChanged() { if (MissionWin() is { } w) w.Stale = true; }   // the windows' frame loop rebuilds a stale window

    internal bool MissionWindowOpen => _mgWins.Any(w => w.Kind == MgKind.Mission);

    void MissionWin(MgWin w)
    {
        var p = _plan;
        var frame = w.Scroll.GetParent<VBoxContainer>();
        foreach (var old in frame.GetChildren().OfType<Control>().Where(c => c.HasMeta("mission_foot")).ToList()) { frame.RemoveChild(old); old.QueueFree(); }
        if (p == null) { Callable.From(() => { if (_mgWins.Contains(w)) CloseMgmt(w); }).CallDeferred(); return; }
        MissionHead(w, p);
        if (w.Min) return;
        KeepTeam(p);
        w.Body.AddThemeConstantOverride("separation", WinPad);   // compact: 16 between the parts, so the Team list starts high (1440 x 810)

        if (p.ListOpen || p.Kind is not MissionKind k) { TypeSection(w, p); if (p.ListOpen) return; }   // the open list stands alone
        else if (k is MissionKind.Rescue or MissionKind.Abduction or MissionKind.Assassination)
        {
            TypeSection(w, p);   // a list of leaders to pick from needs the full width
            TargetSection(p, k);
        }
        else
        {
            // the type and the target side by side: half the height of one under the other
            var cols = Boxed(new HBoxContainer(), WinPad);
            Add(cols);
            var left = Boxed(new VBoxContainer(), 0); left.SizeFlagsHorizontal = SizeFlags.ExpandFill; left.SizeFlagsStretchRatio = 1;
            var right = Boxed(new VBoxContainer(), 0); right.SizeFlagsHorizontal = SizeFlags.ExpandFill; right.SizeFlagsStretchRatio = 1;
            cols.AddChild(left); cols.AddChild(right);
            using (Into(left)) TypeSection(w, p);
            using (Into(right))
            {
                if (k == MissionKind.TrainTalent) { var sec = MissionSection("Where"); using (Into(sec)) TrainingStep(p); }
                else TargetSection(p, k);
            }
        }

        // the two tabs, Team and Decoys, between the target and the foot: built in a box of their own so the strip sits on its page
        bool foilable = p.Kind is not MissionKind fk || Mm.Data.Get(SendKind(fk, p.Target)).Foilable;
        if (!foilable) p.Decoys.Clear();   // rule: m5-missions §Teams, decoys, limits (decoys only on kinds that can be foiled)
        var tabs = Boxed(new VBoxContainer(), WinPad);
        Add(tabs);
        var body = w.Body;
        w.Body = tabs;
        try
        {
            FleetStrip(w,
                ("Team", (p.Chars.Count + p.Sfs.Count).ToString(), null, () => TeamPage(p)),
                ("Decoys", p.Decoys.Count.ToString(), null, () => DecoysPage(p, foilable)));
        }
        finally { w.Body = body; }
        var strip = w.Head.GetChild<Control>(w.Head.GetChildCount() - 1);   // FleetStrip puts its strip in the head: this window's goes over its pages
        w.Head.RemoveChild(strip);
        tabs.AddChild(strip);
        tabs.MoveChild(strip, 0);

        frame.AddChild(MissionFoot(p));   // under the page, outside its scroll: the odds and Send always show
    }

    /// <summary>Lines added inside <c>using (Into(box))</c> go into that box.</summary>
    IDisposable Into(VBoxContainer box)
    {
        var prev = _into;
        _into = box;
        return new Restore(() => _into = prev);
    }

    /// <summary>A part of the page: its title, then what is under it 8 px apart.</summary>
    VBoxContainer MissionSection(string title, string count = null)
    {
        var v = Boxed(new VBoxContainer(), 8);
        v.AddChild(Heading2(title, count));
        Add(v);
        return v;
    }

    // ================================================================== the head

    /// <summary>The head as the other windows': MISSION in the title font with ⋮⋮ – ×, and under it where the team stands.</summary>
    void MissionHead(MgWin w, MissionPlan p)
    {
        var head = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };   // a left drag still moves the window
        head.AddThemeStyleboxOverride("panel", Look.Box(Look.Bg));
        var pad = Pad(FleetHeadPad, FleetHeadPad, HeadTop, FleetHeadPad);
        head.AddChild(pad);
        var parts = Boxed(new VBoxContainer(), 8);
        pad.AddChild(parts);
        var row = Boxed(new HBoxContainer(), NameGap);
        string upper = $"MISSION FROM {p.Home}".ToUpperInvariant();
        float room = WidthOf(w) - 2 * EdgeW - 2 * FleetHeadPad - NameGap - 3 * WinButton - 2 * 4;
        var name = Look.Words(upper, Ui.TitleSize(upper, room), Look.Text);
        name.AddThemeFontOverride("font", Ui.TitleFont);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(name);
        name.ClipText = true;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        row.AddChild(WinButtons(w));
        parts.AddChild(row);
        w.Head.AddChild(head);
    }

    // ================================================================== the type

    /// <summary>
    /// The mission type as a plain dropdown (Paul 2026-12-20: "Dropdown for now"). Shut, it shows the type picked, its one-line explanation and
    /// the skill it needs. Open, every type of your side, each with its line and its skill; the ones that can't go now are grey with the reason.
    /// </summary>
    void TypeSection(MgWin w, MissionPlan p)
    {
        var sec = MissionSection("Mission type");
        string words = p.Kind is MissionKind k ? KindName(k) : "Pick a mission type";
        var dd = FleetAction(words, "Mission type", () => { p.ListOpen = !p.ListOpen; PlanChanged(); },
            "Every mission type, with what it does and the skill it needs. Grey ones can't go now: the reason is beside them.", menu: true);
        dd.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        dd.CustomMinimumSize = new Vector2(p.ListOpen ? 280 : 200, 0);
        var top = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };   // the skill beside the dropdown, under it in a narrow column
        top.AddThemeConstantOverride("h_separation", 12); top.AddThemeConstantOverride("v_separation", 8);
        top.AddChild(dd);
        sec.AddChild(top);
        if (p.ListOpen)
        {
            var list = Boxed(new VBoxContainer(), 0);
            foreach (var kind in ListedKinds()) list.AddChild(TypeRow(p, kind));
            sec.AddChild(list);
            var note = Look.Words("Grey: can't be sent now, with the reason. Picking a type keeps the team.", 12, Look.Soft);
            note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            sec.AddChild(note);
            return;
        }
        if (p.Kind is not MissionKind sel) return;
        var line = Look.Words(GameSession.KindShort(sel, Me, MergedUprising), 12, Look.Text);
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        line.MouseFilter = MouseFilterEnum.Pass;
        line.TooltipText = Ui.Wrap(GameSession.KindHelp(sel, Me, MergedUprising, S.Fog.Params));   // the long explanation stays in the hover
        line.SetMeta(UiTest.FullName, "Mission type help");
        sec.AddChild(line);
        var needs = Boxed(new HBoxContainer(), 8);   // beside the dropdown: the skill it needs
        needs.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        needs.AddChild(Look.Words("Needs:", 12, Look.Muted));
        needs.AddChild(SkillChip(sel, true));
        top.AddChild(needs);
        if (KindRefusal(sel) is string why)
        {
            var no = Look.Words($"Can't go now: {why}.", 12, Bad);
            no.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            no.SetMeta(UiTest.FullName, "Mission refusal");
            sec.AddChild(no);
        }
    }

    /// <summary>The kinds this side's list shows, in the planner's order.</summary>
    IEnumerable<MissionKind> ListedKinds() => OfferedKinds.Where(k => Mm.Data.TryGet(k, out var rec) && !rec.Hidden && rec.AvailableTo(Me) && !FoldedKind(k)
        && (k != MissionKind.BurnTheBooks || S.BooksOffered));   // rule: m5-missions §6b: once burned (or switched off) it is not listed

    string KindName(MissionKind k) => GameSession.KindWords(k, Me, MergedUprising);

    /// <summary>One line of the open list: the name, the one-liner or the reason it can't go, and the skill. A click picks it.</summary>
    Control TypeRow(MissionPlan p, MissionKind k)
    {
        string why = KindRefusal(k);
        bool can = why == null, chosen = p.Kind == k;
        var b = new Button { FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = Ui.Wrap(GameSession.KindHelp(k, Me, MergedUprising, S.Fog.Params)) };
        b.AddThemeStyleboxOverride("normal", Look.Box(chosen ? Look.Band : new Color(0, 0, 0, 0), Look.Line, 0, 0, 0, 1));
        b.AddThemeStyleboxOverride("hover", Look.Box(Look.CellHover, Look.Line, 0, 0, 0, 1));
        b.AddThemeStyleboxOverride("pressed", Look.Box(Look.Band, Look.Line, 0, 0, 0, 1));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.SetMeta(UiTest.FullName, $"Mission type {KindName(k)}");
        b.SetMeta("can", can);
        b.SetMeta("said", can ? GameSession.KindShort(k, Me, MergedUprising) : why);
        var row = Boxed(new HBoxContainer(), 12);
        var name = Look.Words(KindName(k), 16, can ? Look.Text : Look.Soft);
        name.CustomMinimumSize = new Vector2(190, 0);
        row.AddChild(name);
        var said = Look.Words(can ? GameSession.KindShort(k, Me, MergedUprising) : char.ToUpperInvariant(why[0]) + why[1..] + ".", 12, can ? Look.Muted : Look.Soft);
        said.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        said.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        said.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(said);
        var chip = SkillChip(k, can);
        chip.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(chip);
        Fill(b, row, 8, 8);
        // a type that can't go is still picked on a click: the window then says why, and the team can be changed to fit
        b.Pressed += () => { ChooseKind(k); p.ListOpen = false; PlanChanged(); };
        return b;
    }

    /// <summary>The skill a type needs, as a small outlined chip ("Combat and espionage").</summary>
    Control SkillChip(MissionKind k, bool lit)
    {
        string s = SkillFor(k);
        s = s.StartsWith("needs ", StringComparison.Ordinal) ? s[6..] : s;
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var st = Look.Box(new Color(0, 0, 0, 0), lit ? Look.Accent : Look.Line, 1, 1, 1, 1);
        st.ContentMarginLeft = st.ContentMarginRight = 8; st.ContentMarginTop = st.ContentMarginBottom = 2;
        box.AddThemeStyleboxOverride("panel", st);
        box.AddChild(Look.Words(char.ToUpperInvariant(s[0]) + s[1..], 12, lit ? Look.Text : Look.Soft));
        return box;
    }

    // ================================================================== the target

    void TargetSection(MissionPlan p, MissionKind sel)
    {
        var sec = MissionSection("Target");
        using var _ = Into(sec);
        if (sel == MissionKind.SpikeTheHarvester) Line(S.EnemyHarvesterNote, Dim, 13); // rule: m5-harvester §5
        if (sel == MissionKind.BurnTheBooks) Line("The target is Charter.", Dim, 13); // rule: m5-missions §6b Target
        if (sel == MissionKind.Rescue)
        {
            var prisoners = S.MyCharacters.Where(c => c.Status == CharacterStatus.Captured && Cm.LocationOf(c) != null).ToList(); // aboard a fleet too, while it stands at a world (QA-7)
            if (prisoners.Count == 0) Line("None of your characters is held where a team can reach them.", Dim);
            foreach (var c in prisoners)
            {
                var cc = c;
                var b = Act($"{(p.TargetChar == c.Id ? "> " : "")}Rescue {S.CharName(c.Id)} (held{S.HeldWords(c)}{(c.HeldAboard != 0 ? ", which may move on" : "")})", () => { p.TargetChar = cc.Id; p.Target = Cm.LocationOf(cc); PlanChanged(); });
                if (p.TargetChar == c.Id) b.AddThemeColorOverride("font_color", Pending);
            }
        }
        else if (sel is MissionKind.Abduction or MissionKind.Assassination) LeaderTargets(p, sel);
        else
        {
            var row = Boxed(new HBoxContainer(), 16);
            var where = Look.Words(p.Target ?? "No target yet", 16, p.Target == null ? Look.Soft : Look.Text);
            where.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            where.SetMeta(UiTest.FullName, "Mission target");
            row.AddChild(where);
            row.AddChild(FleetAction(_pickMission ? "Cancel the map pick" : p.Target == null ? "Pick on the map" : "Change on the map", "Mission pick target",
                () => { if (_pickMission) CancelMove(); else StartMissionPick(); PlanChanged(); },
                "Then click a system on the map. The route and the arrival day show before you choose. Esc cancels."));
            Add(row);
        }
        if (p.Target == null) return;

        var chk = Mm.CheckStart(PlanOrder(SendKind(sel, p.Target), p.Target, p.TargetChar));
        if (chk.Reason != null) { Line($"{p.Target}: {GameSession.WhyMission(chk.Reason)}.", Bad, 13); return; }
        Line(chk.Ticks == 0 ? $"The team is already at {chk.Target} and starts at once." : $"{chk.Ticks} days on the way to {chk.Target}, arrives day {chk.ArrivalDay}.", Good, 13);
        // a team of special forces aboard one fleet (m5-missions §Spying from orbit 2, 3; Paul 2026-11-27, "Half chance")
        if (OrbitFleet(p) is { } of)
            Line(chk.Target == of.At ? $"From orbit: the team works from {S.NameOf(of)} and never lands. Each guard's chance to spot it is halved while {S.NameOf(of)} stays over {of.At}."
                : $"The team sets out from {S.NameOf(of)} and comes back to it, or to your nearest system if {S.NameOf(of)} is gone or full.", Good, 13);
        if (sel is MissionKind.Abduction or MissionKind.Assassination && p.TargetChar is int tc)
        {
            int max = Mm.Params.AmbushWaitMaxDays;
            if (S.InboundReachDay(tc, chk.Target) is int reach && reach > chk.ArrivalDay)
                Line(Wait(sel, p, chk.ArrivalDay) != null
                    ? $"Spies saw {S.CharName(tc)} heading here, arriving day {reach}. The team lands day {chk.ArrivalDay} and lies in wait for them."
                    : $"Spies saw {S.CharName(tc)} heading here, arriving day {reach}. The team would land day {chk.ArrivalDay}, more than {max} days before them, and come home empty-handed.",
                    Wait(sel, p, chk.ArrivalDay) != null ? Good : Bad, 13);
            else Line($"You last saw {S.CharName(tc)} there. If they have left by the time the team lands, it comes home empty-handed.", Dim, 13);
        }
    }

    // ================================================================== the Team tab

    /// <summary>Drop members who are no longer here or free (a day may have passed), and decoys likewise.</summary>
    void KeepTeam(MissionPlan p)
    {
        string home = p.Home;
        p.Chars.RemoveWhere(id => Cm.Get(id) is not { } c || c.System != home || !CanJoin(c));
        var aboardHere = MySpecialForcesAboardAt(home);
        bool HereAndReady(int id) => S.Host.Economy.Find(id) is { } o && SfReady(o) && (o.AboardShip == 0 ? o.System == home : aboardHere.Any(x => x.Sf.Id == id));
        p.Sfs.RemoveWhere(id => !HereAndReady(id));
        p.Decoys.RemoveWhere(id => !HereAndReady(id) || p.Sfs.Contains(id));
    }

    /// <summary>
    /// Everyone of yours at the team's system, one row each: a tick, the picture, the name and the skills, the skill the type needs bright. Leaders
    /// who can't go are grey with the reason. Special forces aboard your fleets here are listed too (m5-missions §Spying from orbit 1).
    /// </summary>
    void TeamPage(MissionPlan p)
    {
        string home = p.Home;
        Lead($"Leaders and special forces at {home}. Tick who goes. The skill the mission needs is bright.");
        var list = Boxed(new VBoxContainer(), 0);
        Add(list);
        var here = S.MyCharacters.Where(c => c.Status != CharacterStatus.Dead && Cm.LocationOf(c) == home).OrderBy(c => S.CharName(c.Id), StringComparer.Ordinal).ToList();
        foreach (var c in here)
        {
            bool can = CanJoin(c);
            int id = c.Id;
            list.AddChild(MemberRow($"Team {S.CharName(id)}", LeaderPicture(c, can, BackgroundOf(c)), S.CharName(id), "leader", LeaderSkills(c, p.Kind),
                can ? null : NotJoinReason(c), null, p.Chars.Contains(id), can, on => { if (on) p.Chars.Add(id); else p.Chars.Remove(id); PlanChanged(); }));
        }
        foreach (var (o, fl) in MySpecialForcesAt(home).Select(o => (Sf: o, Fleet: (Fleet)null)).Concat(MySpecialForcesAboardAt(home)))
        {
            bool can = SfReady(o);
            int id = o.Id;
            string what = fl == null ? "special force" : $"special force, aboard {S.NameOf(fl)}";
            string warn = can && p.Kind is MissionKind k && !SfCanDo(o, k) ? $"can't do {KindName(k)}" : null;
            string busy = !can ? SpecialForceState(o) : p.Decoys.Contains(id) ? "a decoy: untick it in Decoys to put it in the team" : null;
            list.AddChild(MemberRow($"Team {S.SpecialForceName(id)}", SfPicture(o, can), S.SpecialForceName(id), what, SfSkills(o, p.Kind, false), busy, warn,
                p.Sfs.Contains(id), can && !p.Decoys.Contains(id), on => { if (on) p.Sfs.Add(id); else p.Sfs.Remove(id); PlanChanged(); }));
        }
        if (list.GetChildCount() == 0) Line("None of your leaders or special forces is here.", Dim, 13);
    }

    bool SfCanDo(EconObject o, MissionKind k) =>
        S.Host.Troops.Data.SpecialForce(o.Class) is { } sf && Mm.Data.TryGet(SendKind(k, _plan?.Target), out var rec) && (sf.MissionBit & rec.SpecialForceMask) != 0;

    /// <summary>The skills shown for a mission type: the four mission skills, or the research skill for research; the needed ones lit.</summary>
    static Skill[] NeededSkills(MissionKind? k) => k switch
    {
        MissionKind.Diplomacy => new[] { Skill.Diplomacy },
        MissionKind.Espionage or MissionKind.Reconnaissance => new[] { Skill.Espionage },
        MissionKind.Sabotage or MissionKind.SpikeTheHarvester or MissionKind.BurnTheBooks => new[] { Skill.Combat, Skill.Espionage },
        MissionKind.Rescue or MissionKind.Abduction or MissionKind.Assassination => new[] { Skill.Combat },
        MissionKind.InciteUprising or MissionKind.SubdueUprising or MissionKind.Recruitment => new[] { Skill.Leadership },
        MissionKind.ShipResearch => new[] { Skill.ShipDesign },
        MissionKind.FacilityResearch => new[] { Skill.FacilityDesign },
        MissionKind.TroopResearch => new[] { Skill.TroopTraining },
        _ => Array.Empty<Skill>(),
    };

    static string SkillName(Skill s) => s switch
    {
        Skill.ShipDesign => "Ship design", Skill.FacilityDesign => "Facility design", Skill.TroopTraining => "Troop training", _ => s.ToString(),
    };

    List<(string Name, int Value, bool Lit)> LeaderSkills(CharacterRecord c, MissionKind? k)
    {
        var need = NeededSkills(k);
        var shown = new List<Skill> { Skill.Diplomacy, Skill.Espionage, Skill.Combat, Skill.Leadership };
        foreach (var s in need) if (!shown.Contains(s)) shown.Insert(0, s);
        return shown.Select(s => (SkillName(s), Cm.EffectiveSkill(c, s), need.Contains(s))).ToList();
    }

    /// <summary>A special force's class skills (espionage, combat, leadership); <paramref name="decoy"/>: espionage is the one lit, as a decoy's.</summary>
    List<(string Name, int Value, bool Lit)> SfSkills(EconObject o, MissionKind? k, bool decoy)
    {
        if (S.Host.Troops.Data.SpecialForce(o.Class) is not { } sf) return new();
        var need = decoy ? new[] { Skill.Espionage } : NeededSkills(k);
        return new List<(string, int, bool)>
        {
            ("Espionage", sf.Espionage, need.Contains(Skill.Espionage)), ("Combat", sf.Combat, need.Contains(Skill.Combat)), ("Leadership", sf.Leadership, need.Contains(Skill.Leadership)),
        };
    }

    Control SfPicture(EconObject o, bool can)
    {
        var tile = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(LeaderArt.W, LeaderArt.H) };
        tile.AddThemeStyleboxOverride("panel", Look.Box(Look.PicTile));
        var pic = UnitPicIcon(UnitIcon.Kind.Agent, Me == Side.Hand, 1, can ? Ui.You : Look.Soft, o.Class);
        pic.SizeFlagsHorizontal = pic.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        tile.AddChild(pic);
        return tile;
    }

    /// <summary>
    /// One member row: the tick, the picture (120 x 72, as on the cards), then the name with what it is, the skills (needed ones bright, the others
    /// in the soft grey), and a grey reason or an amber warning. The whole row ticks. Disabled rows show their reason and don't tick.
    /// </summary>
    Control MemberRow(string key, Control picture, string name, string what, List<(string Name, int Value, bool Lit)> skills, string why, string warn,
        bool on, bool can, Action<bool> toggle)
    {
        var b = new Button { FocusMode = FocusModeEnum.None, Disabled = !can, MouseDefaultCursorShape = can ? CursorShape.PointingHand : CursorShape.Arrow };
        foreach (var state in new[] { "normal", "pressed", "disabled" }) b.AddThemeStyleboxOverride(state, Look.Box(new Color(0, 0, 0, 0), Look.Line, 0, 0, 0, 1));
        b.AddThemeStyleboxOverride("hover", Look.Box(Look.CellHover, Look.Line, 0, 0, 0, 1));
        b.AddThemeStyleboxOverride("hover_pressed", Look.Box(Look.CellHover, Look.Line, 0, 0, 0, 1));
        b.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        b.SetMeta(UiTest.FullName, key);
        b.SetMeta("ticked", on);
        var row = Boxed(new HBoxContainer(), 12);
        var tick = new TextureRect { Texture = Ui.TickIcon(on, !can), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            StretchMode = TextureRect.StretchModeEnum.KeepCentered };
        row.AddChild(tick);
        picture.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(picture);
        var words = Boxed(new VBoxContainer(), 4);
        words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        words.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var top = Boxed(new HBoxContainer(), 8);
        top.AddChild(Look.Words(name, 16, can ? Look.Text : Look.Soft));
        var w = Look.Words(what, 12, Look.Soft);
        w.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(w);
        words.AddChild(top);
        var sk = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore };
        sk.AddThemeConstantOverride("h_separation", 12);
        foreach (var (n, v, lit) in skills) sk.AddChild(Look.Words($"{n} {v}", 12, lit && can ? Look.Text : Look.Soft));
        words.AddChild(sk);
        if (why != null) { var l = Look.Words(why, 12, Look.Soft); l.AutowrapMode = TextServer.AutowrapMode.WordSmart; words.AddChild(l); }
        if (warn != null) { var l = Look.Words(warn, 12, Pending); l.AutowrapMode = TextServer.AutowrapMode.WordSmart; words.AddChild(l); }
        row.AddChild(words);
        Fill(b, row, 8, 8);
        b.Pressed += () => toggle(!on);
        return b;
    }

    // ================================================================== the Decoys tab

    /// <summary>
    /// Decoys (Classic's name, Paul 2026-12-20: "a bait or distraction tab as we had in the original game, with a clear explanation"): special forces
    /// sent ahead of the team to pull the guards away. What they are first, in plain words, then the special forces here who are not in the team.
    /// rule: m5-missions §Teams, decoys, limits (any completed, free special force of the side; never a leader; only on kinds that can be foiled),
    /// §3 (the decoy pass: each guard checks a decoy first; one who fools it keeps going, one who is spotted fights and leaves).
    /// </summary>
    void DecoysPage(MissionPlan p, bool foilable)
    {
        var box = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var st = Look.Box(Look.Bg, Look.Line, 1, 1, 1, 1);
        st.ContentMarginLeft = st.ContentMarginRight = 16; st.ContentMarginTop = st.ContentMarginBottom = 12;
        box.AddThemeStyleboxOverride("panel", st);
        var v = Boxed(new VBoxContainer(), 8);
        box.AddChild(v);
        v.AddChild(Heading2("What are decoys?"));
        foreach (var text in new[]
        {
            "Decoys go in ahead of your team to pull the guards away from it. Every guard at the target checks a decoy first. A decoy who fools a guard keeps the next one busy too. A decoy who is spotted is caught or killed, and your team faces that guard itself.",
            "Decoys never do the mission. Only special forces can be decoys. A decoy's espionage is what counts: the best one matters most, and each extra decoy helps less.",
        })
        {
            var l = Look.Words(text, 12, Look.Muted);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            v.AddChild(l);
        }
        box.SetMeta(UiTest.FullName, "Decoys explained");
        Add(box);

        if (!foilable && p.Kind is MissionKind k)
        {
            Line($"Nobody can catch a {KindName(k)} team, so decoys have nothing to do on it.", Dim, 13);
            return;
        }
        var all = MySpecialForcesAt(p.Home).Select(o => (Sf: o, Fleet: (Fleet)null)).Concat(MySpecialForcesAboardAt(p.Home)).Where(x => !p.Sfs.Contains(x.Sf.Id)).ToList();
        var sec = MissionSection($"Special forces at {p.Home}, not in the team");
        if (all.Count == 0) { using (Into(sec)) Line("None here. Train special forces at a training facility, or bring some here.", Dim, 13); return; }
        var list = Boxed(new VBoxContainer(), 0);
        sec.AddChild(list);
        foreach (var (o, fl) in all)
        {
            bool can = SfReady(o);
            int id = o.Id;
            int esp = S.Host.Troops.Data.SpecialForce(o.Class)?.Espionage ?? 0;
            string what = fl == null ? "special force" : $"special force, aboard {S.NameOf(fl)}";
            string why = !can ? SpecialForceState(o) : null;
            string warn = can && esp <= 0 ? "espionage 0: no use as a decoy" : null;
            list.AddChild(MemberRow($"Decoy {S.SpecialForceName(id)}", SfPicture(o, can), S.SpecialForceName(id), what, SfSkills(o, p.Kind, true), why, warn,
                p.Decoys.Contains(id), can, on => { if (on) p.Decoys.Add(id); else p.Decoys.Remove(id); PlanChanged(); }));
        }
    }

    // ================================================================== the foot: odds and Send

    /// <summary>
    /// The odds as a word and a range (Paul 2026-12-20: "Word with a range"), "Odds: fair (about 40 to 60% a try)", from the core's estimate on
    /// what your side has seen of the target (<see cref="MissionModule.Odds"/>); when you have never looked at it, the guards are unknown. Then when
    /// the first result comes, and Send.
    /// </summary>
    Control MissionFoot(MissionPlan p)
    {
        var foot = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        foot.SetMeta("mission_foot", true);
        var line = Look.Box(Look.Bg, Look.Line, 0, 1, 0, 0);   // on the head's surface, a line above
        line.ContentMarginLeft = line.ContentMarginRight = WinPad; line.ContentMarginTop = line.ContentMarginBottom = 16;   // in line with the page
        foot.AddThemeStyleboxOverride("panel", line);
        var v = Boxed(new VBoxContainer(), 8);
        foot.AddChild(v);

        MissionKind? sel = p.Kind;
        string target = p.Target;
        bool ready = sel is MissionKind && target != null;
        var chk = ready ? Mm.CheckStart(PlanOrder(SendKind(sel.Value, target), target, p.TargetChar)) : null;
        bool ok = chk != null && chk.Reason == null;
        if (ok)
        {
            var k = SendKind(sel.Value, target);
            var odds = Mm.Odds(PlanOrder(k, target, p.TargetChar), S.Fog.Picture(Me, chk.Target));
            if (odds != null)
            {
                var (words, tip) = OddsWords(odds);
                var l = Look.Words(words, 16, Look.Text);
                l.MouseFilter = MouseFilterEnum.Pass;
                l.TooltipText = Ui.Wrap(tip);
                l.SetMeta(UiTest.FullName, "Mission odds");
                v.AddChild(l);
            }
            var rec = Mm.Data.Get(k);
            // rule: m5-missions §Targets (Lying in wait): a team that lands before the leader it waits for counts from his arrival day
            int from = Wait(sel.Value, p, chk.ArrivalDay) is int r ? r : chk.ArrivalDay;
            var first = Look.Words($"First result between day {from + rec.TimerMin} and day {from + rec.TimerMin + rec.TimerSpread}{(rec.Repeats ? "; then it keeps working until you recall it" : "")}.", 12, Look.Muted);
            first.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            v.AddChild(first);
        }
        string send = sel is MissionKind s && target != null ? $"Send: {KindName(s)} on {target}" : "Send";
        string tipSend = ok ? "Starts as soon as the clock moves. The core judges the order then; a refusal comes back in Logs (E)."
            : sel == null ? "Pick a mission type first." : target == null ? "Pick a target first." : GameSession.WhyMission(chk.Reason);
        var b = FleetAction(send, send, ConfirmMission, tipSend, !ok);
        b.SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
        v.AddChild(b);
        return foot;
    }

    /// <summary>The odds line and its hover. The word follows the middle of the range: good from 70%, fair from 40%, poor from 15%, else hopeless.</summary>
    static (string Words, string Tip) OddsWords(MissionOdds o)
    {
        string range = o.Low == o.High ? $"about {o.High}%" : $"about {o.Low} to {o.High}%";
        if (!o.GuardsKnown)
            return ($"Odds: unknown (at most {o.High}% a try)", "You have never looked at what guards the target. Without guards a try would succeed this often; send Espionage first to know more.");
        int mid = (o.Low + o.High) / 2;
        string word = mid >= 70 ? "good" : mid >= 40 ? "fair" : mid >= 15 ? "poor" : "hopeless";
        string guards = o.Guards == 0 ? "No guard seen there." : o.Guards == 1 ? "One guard seen there." : $"{o.Guards} guards seen there.";
        string seen = o.SeenDay is int d ? $" Last seen on day {d}; it may have changed." : "";
        return ($"Odds: {word} ({range} a try)",
            $"The chance that one try succeeds and nobody catches the team, from what your side has seen. {guards}{seen} The range covers what you can't see, like the skill of the enemy's officers.");
    }
}
