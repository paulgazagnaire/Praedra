using System;
using Godot;

namespace PraedraViewer.Battle.Space;

/// <summary>What a heavy shell does to everything solid that is no ship (check G8, orders 142 and 164). A player sees from it what kept the shell off: stone smokes in its own colour, ice bursts white and does not burn, steel throws sparks, a field goes up in brown earth.</summary>
public sealed partial class SpaceScene
{
    SpaceStruck _struck;
    static readonly Vector3 IceLit = new(0.55f, 0.86f, 1.0f), IceFlash = new(1.9f, 2.9f, 3.5f);

    void RockHit(Vector3 at, Vector3 back, float age, int seed, SpaceWar.Blow blow)
    {
        if (age > SpaceWar.RockLasts) return; var (what, dust) = _struck.At(blow.Stone); var up = Vector3.Up; bool ice = what == SolidKind.Ice, steel = what == SolidKind.Steel, soil = what == SolidKind.Soil, leads = blow.Lead == null; float big = leads ? 1 + 0.09f * Math.Min(4, blow.Others) : 0.55f;
        if (age < 0.12f) Fx.Glow(at + back * 10, (soil ? 60 : 90) * big, (ice ? IceFlash : soil ? new Vector3(1.9f, 1.5f, 0.9f) : new Vector3(3.2f, 2.8f, 2.0f)) * (1 - age / 0.12f), 1.6f, 20);
        if (leads)
        {
            float light = age < 0.05f ? 1 : MathF.Pow(Math.Max(0, 1 - age / (ice ? 0.45f : steel ? 1.1f : 0.9f)), 1.7f) * (soil ? 0.5f : ice ? 0.6f : 1); if (light > 0) { if (Parts.FireLight) Field.Light(at, (ice ? IceLit : FireLight) * 14 * light, 320); Lamp(at + back * 60 + up * 40, ice ? IceLit : FireLit, 26 * light, 320 * FieldReach); }
            Clouds(); for (int i = 0, n = 3 + Math.Min(2, blow.Others) + seed % 2; i < n; i++) Broken(i);
        }
        if (!ice && !soil) Sparks(at, back, steel ? 105 : 80, age, seed, leads ? steel ? 40 : 24 : 10, 0.8f); if (steel && leads) Drips();
        for (int i = 0, n = leads ? ice ? 16 : soil ? 12 : 9 : 4; i < n; i++) Chip(i);

        void Clouds()
        {
            if (ice) // steam: white, thin, wide, and soon gone
            {
                for (int i = 0; i < 5; i++) { float old = age - i * 0.04f, lasts = 6.2f - 0.5f * i; if (old <= 0 || old > lasts) continue; float x = old / lasts; var p = at + (back * (0.5f + 0.6f * H(seed, i + 10)) + HV(seed, i + 20) * 1.7f + up * 0.4f) * (240 * big * (1 - MathF.Exp(-old * 1.3f))); Bursts.Ball(p, (34 + 118 * MathF.Sqrt(x)) * big, dust * 1.25f, 0.68f * (1 - x) * (1 - x) * Soft(0, 0.12f, old), 0, H(seed, i + 30), 0.25f + 0.65f * x, old * 0.1f); }
                return;
            }
            if (!soil && age < (steel ? 0.8f : 1.2f)) { float all = steel ? 0.8f : 1.2f, x = age / all; Bursts.Ball(at + back * 14, (steel ? 40 : 48) * big * Curve(x, [0, 0.17f, 1], [0.4f, 1, 1.3f]), Ash, 1 - Soft(0.58f, 1, x), Curve(x, [0, 0.17f, 0.58f, 0.92f], [1.7f, 1.0f, 0.4f, 0]), H(seed, 1), 0.8f * x, age * 0.2f); }
            // dust of that very stone that rolls out and hangs; of earth more of it, and it goes up like a fountain; of steel only a little smoke
            for (int i = 0, n = soil ? 8 : steel ? 3 : 6; i < n; i++)
            {
                float old = age - i * (soil ? 0.09f : 0.06f), lasts = (soil ? 9.5f : steel ? 5 : 7.5f) - 0.7f * i; if (old <= 0 || old > lasts) continue; float x = old / lasts; var way = soil ? back * (0.55f + 0.65f * H(seed, i + 10)) + HV(seed, i + 20) * (0.5f + 0.13f * i) + up * 0.55f : back * (0.35f + 0.5f * H(seed, i + 10)) + HV(seed, i + 20) * 1.5f + up * 0.5f;
                Bursts.Ball(at + way * ((soil ? 60 + 34 * i : steel ? 120 : 165) * big * (1 - MathF.Exp(-old * 0.8f))), (30 + (soil ? 100 : steel ? 58 : 88) * MathF.Sqrt(x)) * big, dust, (steel ? 0.55f : soil ? 0.80f : 0.72f) * (1 - x) * (1 - 0.5f * x) * Soft(0, 0.2f, old), 0, H(seed, i + 30), 0.15f + 0.6f * x, old * 0.08f);
            }
        }

        // splinters: lit by the sun, tumbling away. Of ice they flash up when they turn, of steel they are glowing at first
        void Chip(int i)
        {
            var d = (back * 0.9f + HV(seed, i + 100) * 1.7f + up * 0.4f).Normalized(); float v = (ice ? 45 : 25) + 85 * H(seed, i + 120), life = (ice ? 3.5f : 5) + 4.5f * H(seed, i + 140); if (age > life) return; var p = at + d * (v * (1 - MathF.Exp(-age * 0.35f)) / 0.35f); var axis = HV(seed, i + 160).Normalized(); var x = axis.Cross(MathF.Abs(axis.Y) < 0.9f ? up : Vector3.Right).Normalized().Rotated(axis, age * (0.6f + 2.2f * H(seed, i + 170))); var y = axis.Cross(x);
            float size = 4 + (soil ? 8 : 11) * H(seed, i + 180) * H(seed, i + 190), sun = MathF.Abs(x.Dot(_place.Sun.Way)); var ink = steel ? new Vector3(0.24f, 0.235f, 0.23f) : dust;
            Fx.Plate(p, x * size, y * size * (0.45f + 0.4f * H(seed, i + 200)), ink * (ice ? 0.7f + 3.4f * sun * sun * sun * sun : 0.8f + 0.9f * sun), Math.Min(1, (life - age) * 0.8f), H(seed, i + 210), steel ? Math.Max(0, 1 - age / 2.2f) : 0);
        }

        // drops of molten steel that fall out of the hole for some seconds
        void Drips()
        {
            for (int i = 0; i < 14; i++) { float from = 0.25f + 3.2f * H(seed, i + 300), old = age - from, life = 0.7f + 0.8f * H(seed, i + 310); if (old < 0 || old > life) continue; var d = (back * 0.8f + HV(seed, i + 320) * 1.5f + up * 0.2f).Normalized() * (26 + 44 * H(seed, i + 330)); var p = at + d * old - up * old * old * 5; float k = (1 - old / life) * (1 - from / 4); Fx.Streak(p - d * 0.12f, p, 0.5f, 1.3f, new Vector3(6.4f, 4.4f, 1.9f) * k, Math.Min(1, k * 2)); }
        }

        // lumps that break off: solid, 14 to 56 m across, and they roll away slowly
        void Broken(int i)
        {
            float life = 15 + 6 * H(seed, i + 340); if (age > life) return; // each to another side, never two in a row behind each other
            var side = back.Cross(MathF.Abs(back.Y) < 0.9f ? up : Vector3.Right).Normalized(); var d = back.Rotated(side, 0.45f + 0.75f * H(seed, i + 350)).Rotated(back, 6.28f * H(seed, 351) + 2.4f * i + 0.6f * H(seed, i + 352)); float v = 13 + 34 * H(seed, i + 360), size = (i == 0 ? 20 + 8 * H(seed, 370) : 7 + 13 * H(seed, i + 370)) * Soft(0.12f, 0.6f, age) * (1 - Soft(0.72f, 1, age / life)); // the deep takes them
            var axis = HV(seed, i + 380).Normalized(); _struck.Add(blow.Stone, at + d * (16 + v * age) - up * (age * age * 0.35f), new Basis(axis, 6 * H(seed, i + 390) + age * (0.25f + 0.9f * H(seed, i + 400))), size);
        }
    }
}
