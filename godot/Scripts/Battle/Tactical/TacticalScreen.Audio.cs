using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Praedra.Core.Battle;
using Praedra.Core.TacticalBattle;

using Side = Praedra.Core.Clock.Side;

namespace PraedraViewer.Battle;

// Sound (design brief: sound in the first version; screen brief step 4). Every sound is made in code by tools/sounds/make_sounds.py and
// listed in godot/audio/battle/SOUND-SOURCES.md. What plays is decided by the engine's events, never by the screen guessing: a gun per
// Salvo by its weapon, a hit on shield or hull per Damage when the bolts land, an explosion per UnitDestroyed by hull size, a jump per
// retreat, alarms for your losses, enemy sighted and the closing field, a confirmation per order you give and a buzz per refusal; a fighter
// fly-by per launch and now and then while a squadron fires.
// Battle sounds sit where they happen on screen (left/right and fainter the farther from the middle) and get quieter as you zoom out;
// a cap on voices and on repeats of one sound keeps a big battle loud but not a wall of noise.
public partial class TacticalScreen
{
    /// <summary>Master volume of the battle sounds, 0..1 (the Sound chip mutes). A third of the first build's 0.8 (Admiral, after Paul's first
    /// play: the made-in-code set is rejected and waits for recorded sounds).</summary>
    public static float SoundVolume = 0.27f;
    bool _muted;

    const int WorldVoices = 20, UiVoices = 4;
    /// <summary>At most this many starts of one sound in one 100 ms window (a 30-gun salvo is not 30 sounds).</summary>
    const int RepeatCap = 3;
    /// <summary>Delay from a salvo to its hit sounds: about when the bolts land (bolts are spread over the first second).</summary>
    const float HitDelay = 0.35f;

    readonly Dictionary<string, AudioStream[]> _sfx = new();
    readonly List<AudioStreamPlayer2D> _voices = new();
    readonly List<AudioStreamPlayer> _uiVoices = new();
    AudioStreamPlayer _engine;
    readonly Dictionary<string, (double window, int count)> _repeats = new();
    readonly List<(float wait, string name, Vector3 at, float db)> _later = new();
    readonly RandomNumberGenerator _sfxRng = new() { Seed = 4242 };
    double _now;
    double _lastSighted = -10;
    /// <summary>Sounds started, by name (the scripted check reads it; the cloud has no speakers).</summary>
    public readonly SortedDictionary<string, int> SoundsPlayed = new();

    void BuildAudio()
    {
        foreach (var name in new[] { "gun-laser", "gun-heavy", "gun-ion", "gun-torpedo", "hit-shield", "hit-hull", "fighter-pass" })
            _sfx[name] = new[] { Load(name + "-1"), Load(name + "-2") }.Where(s => s != null).ToArray();
        foreach (var name in new[] { "explosion-small", "explosion-large", "jump-out", "ui-select", "ui-move", "ui-attack", "ui-refused",
                     "alarm-ship-lost", "alarm-closing", "alarm-interdiction", "alarm-sighted" })
            _sfx[name] = new[] { Load(name) }.Where(s => s != null).ToArray();
        // sound slots with no recording of their own yet: they borrow the order confirmation until Paul hears the set (sounds frozen, #592)
        foreach (var name in new[] { "ui-launch", "ui-recall", "ui-jump" })
            _sfx[name] = ResourceLoader.Exists($"res://audio/battle/{name}.ogg") ? new[] { Load(name) } : _sfx.GetValueOrDefault("ui-move") ?? Array.Empty<AudioStream>();
        var root = new Node { Name = "Sound" };
        AddChild(root);
        for (int i = 0; i < WorldVoices; i++)
        {
            var v = new AudioStreamPlayer2D { MaxDistance = 2200, Attenuation = 1.4f, PanningStrength = 0.8f };
            root.AddChild(v); _voices.Add(v);
        }
        for (int i = 0; i < UiVoices; i++) { var v = new AudioStreamPlayer(); root.AddChild(v); _uiVoices.Add(v); }
        if (Load("engine-loop") is AudioStreamOggVorbis loop)
        {
            loop.Loop = true;
            _engine = new AudioStreamPlayer { Stream = loop, VolumeDb = -60 };
            root.AddChild(_engine);
            _engine.Play();
        }
    }

    static AudioStream Load(string name)
    {
        string path = $"res://audio/battle/{name}.ogg";
        if (!ResourceLoader.Exists(path)) { GD.PrintErr($"battle sound missing: {path}"); return null; }
        return GD.Load<AudioStream>(path);
    }

    float MasterDb => _muted || SoundVolume <= 0.001f ? -80 : Mathf.LinearToDb(SoundVolume);

    /// <summary>Quieter as the camera pulls back: 0 dB at 12 km, about -6 dB at the whole-field zoom.</summary>
    float ZoomDb => -Mathf.Clamp(6f * Mathf.Log(Math.Max(_dist, 1000f) / 12000f) / Mathf.Log(2f) * 0.6f, -3f, 12f);

    bool Allow(string name)
    {
        double window = Math.Floor(_now * 10);
        if (_repeats.TryGetValue(name, out var r) && r.window == window)
        {
            if (r.count >= RepeatCap) return false;
            _repeats[name] = (window, r.count + 1);
        }
        else _repeats[name] = (window, 1);
        return true;
    }

    /// <summary>A battle sound where it happens. Skipped when muted, off screen behind the camera, or past the repeat cap.</summary>
    void PlayAt(string name, Vector3 at, float db = 0f)
    {
        if (_muted || !_sfx.TryGetValue(name, out var takes) || takes.Length == 0 || _cam.IsPositionBehind(at) || !Allow(name)) return;
        var p = _cam.UnprojectPosition(at);
        // a free voice, else the one that started first
        var v = _voices.FirstOrDefault(x => !x.Playing) ?? _voices.OrderBy(x => x.GetPlaybackPosition() < 0.05f ? 1 : 0).ThenByDescending(x => x.GetPlaybackPosition()).First();
        v.Stream = takes[_sfxRng.RandiRange(0, takes.Length - 1)];
        v.GlobalPosition = p;
        v.VolumeDb = MasterDb + ZoomDb + db;
        v.PitchScale = _sfxRng.RandfRange(0.94f, 1.06f);
        v.Play();
        SoundsPlayed[name] = SoundsPlayed.GetValueOrDefault(name) + 1;
    }

    /// <summary>An interface sound (orders, alarms): not placed, same loudness at every zoom.</summary>
    void PlayUi(string name, float db = 0f)
    {
        if (_muted || !_sfx.TryGetValue(name, out var takes) || takes.Length == 0 || !Allow(name)) return;
        var v = _uiVoices.FirstOrDefault(x => !x.Playing) ?? _uiVoices[0];
        v.Stream = takes[0];
        v.VolumeDb = MasterDb + db;
        v.Play();
        SoundsPlayed[name] = SoundsPlayed.GetValueOrDefault(name) + 1;
    }

    void AudioProcess(float dt, float battleDt)
    {
        _now += dt;
        // hits wait for their bolts, and stop while the battle is paused
        for (int i = _later.Count - 1; i >= 0; i--)
        {
            var l = _later[i];
            l.wait -= battleDt;
            if (l.wait <= 0) { _later.RemoveAt(i); PlayAt(l.name, l.at, l.db); }
            else _later[i] = l;
        }
        if (_engine == null) return;
        // engines: the hum grows with the ships moving on screen (all you see, both sides); silent while paused or over
        int moving = 0;
        if (!_paused && !_ended)
            foreach (var d in _draw.Values)
                if (d.Visible && !d.Gone && (d.Cur - d.Prev).LengthSquared() > 1f && !_cam.IsPositionBehind(d.Shown)) moving++;
        float target = moving == 0 ? -60f : -24f + 4f * Mathf.Log(moving) / Mathf.Log(2f);
        target = Math.Min(target, -10f) + MasterDb + ZoomDb;
        _engine.VolumeDb = Mathf.Lerp(_engine.VolumeDb, target, Math.Min(1f, dt * 2.5f));
    }

    // ---------------------------------------------------------------- from the engine's events

    void SoundSalvo(Salvo s)
    {
        string gun = s.Weapon switch
        {
            WeaponKind.HeavyCannon => "gun-heavy",
            WeaponKind.IonCannon => "gun-ion",
            WeaponKind.Torpedo => "gun-torpedo",
            _ => "gun-laser",
        };
        // louder for a bigger salvo: +0 dB for 1 gun, about +6 dB for 16
        float db = Mathf.Clamp(1.5f * Mathf.Log(Math.Max(1, s.Guns)) / Mathf.Log(2f), 0, 6) - 6;
        if (s.Shooter >= 0 && _draw.TryGetValue(s.Shooter, out var sh) && sh.Visible) PlayAt(gun, sh.Shown, db);
        else if (_draw.TryGetValue(s.Target, out var tg) && tg.Visible) PlayAt(gun, tg.Shown, db - 9); // a shooter you cannot see: faint, at the target
    }

    /// <summary>A carrier's squadrons go out: the fly-by at the carrier (one a launch, however many squadrons).</summary>
    void SoundLaunch(int carrier) { if (_draw.TryGetValue(carrier, out var d) && d.Visible) PlayAt("fighter-pass", d.Shown, -3); }

    /// <summary>When a squadron fires: its fly-by now and then (at most one every 4 s a squadron), under the guns; the guns play as for any salvo.</summary>
    void SoundSquadron(Salvo s)
    {
        if (s.Shooter < 0 || !_draw.TryGetValue(s.Shooter, out var d) || !d.Squad || !d.Visible) return;
        if (_now - _passAt.GetValueOrDefault(s.Shooter, -10) < 4) return;
        _passAt[s.Shooter] = _now;
        PlayAt("fighter-pass", d.Shown, -6);
    }

    readonly Dictionary<int, double> _passAt = new();

    void SoundDamage(Damage d)
    {
        if (!_draw.TryGetValue(d.Target, out var t) || !t.Visible) return;
        if (d.ShieldLost > 0) _later.Add((HitDelay, "hit-shield", t.Shown, -5));
        if (d.HullLost > 0) _later.Add((HitDelay + 0.05f, "hit-hull", t.Shown, -3));
    }

    void SoundDestroyed(int id)
    {
        if (!_draw.TryGetValue(id, out var d)) return;
        bool big = d.C?.Size is SizeClass.Large or SizeClass.Huge;
        PlayAt(big ? "explosion-large" : "explosion-small", d.Shown, big ? 2 : 0);
        if (_you != null && IsYours(id) && !d.Squad) PlayUi("alarm-ship-lost", -4); // no alarm when you only watch, nor for each squadron
    }

    void SoundJump(int id) { if (_draw.TryGetValue(id, out var d)) PlayAt("jump-out", d.Shown, -2); }

    void SoundSighted()
    {
        if (_fogOff || _now - _lastSighted < 2.5) return; // one ping for a group coming into sight
        _lastSighted = _now;
        PlayUi("alarm-sighted", -8);
    }

    void SoundOrder(TacticalOrder o)
    {
        switch (o)
        {
            case AttackOrder: PlayUi("ui-attack", -10); break;
            case MoveOrder or PlaceOrder: PlayUi("ui-move", -10); break;
            default: PlayUi("ui-select", -10); break;
        }
    }
}
