using System.Numerics;

namespace Praedra.Core.SpaceBattle;

/// <summary>
/// Whole-number geometry of the space battle: angles in millionths of a degree (0 = north, clockwise), a sine table built in whole numbers, the direction
/// of a vector, and whole-number roots. Nothing here uses floating point, so a battle is the same to the last bit on every machine.
/// rule: m7-space-battle §1.3, §1.4, §1.5
/// </summary>
public static class SpaceMath
{
    /// <summary>One full turn in millionths of a degree. rule: m7-space-battle §1.3</summary>
    public const int Turn = 360_000_000;
    public const int HalfTurn = Turn / 2;
    public const int QuarterTurn = Turn / 4;
    public const int Degree = 1_000_000;

    /// <summary>Sine and cosine are scaled by 2^30. rule: m7-space-battle §1.4</summary>
    public const int UnitShift = 30;
    public const long Unit = 1L << UnitShift;

    private const int Entries = 9000;    // hundredths of a degree from 0 to 90. rule: m7-space-battle §1.4
    private const int EntryStep = 10_000; // one entry in millionths of a degree
    private static readonly int[] _sine = BuildTable();

    /// <summary>The table itself, for the checksum test (T2).</summary>
    internal static IReadOnlyList<int> SineTable => _sine;

    /// <summary>Taylor series in whole numbers, 96 bits behind the point: x - x^3/3! + x^5/5! ... rule: m7-space-battle §1.4</summary>
    private static int[] BuildTable()
    {
        const int bits = 96;
        // pi x 2^96, rounded down
        var pi = BigInteger.Parse("248902613312231085230521944622");
        var t = new int[Entries + 1];
        for (int i = 0; i <= Entries; i++)
        {
            BigInteger x = pi * i / (2 * Entries), x2 = x * x >> bits, term = x, sum = x;
            for (int k = 1; !term.IsZero; k++)
            {
                term = -(term * x2 >> bits) / (2 * k * (2 * k + 1));
                sum += term;
                if (k > 40) break;
            }
            t[i] = (int)((sum + (BigInteger.One << (bits - UnitShift - 1))) >> (bits - UnitShift)); // nearest
        }
        return t;
    }

    // where the search of Direction begins: for x : y (or y : x) = k / Slopes, the last entry i with x cos(i) >= y sin(i)
    private const int Slopes = 1024;
    private static readonly int[] _byX = Enumerable.Range(0, Slopes + 1).Select(k => Last(k, Slopes)).ToArray(), _byY = Enumerable.Range(0, Slopes + 1).Select(k => Last(Slopes, k)).ToArray();

    private static int Last(long x, long y)
    {
        int i = Entries - 1;
        while (i > 0 && x * _sine[Entries - i] - y * _sine[i] < 0) i--;
        return i;
    }

    /// <summary>Angle brought into 0 .. 359,999,999.</summary>
    public static int Wrap(long a)
    {
        a %= Turn;
        return (int)(a < 0 ? a + Turn : a);
    }

    /// <summary>The shorter way from one heading to another, -180 (not reached) to +180 degrees; plus = starboard, also when both ways are equal. rule: m7-space-battle §5.1</summary>
    public static int Delta(int from, int to)
    {
        int d = Wrap((long)to - from);
        return d > HalfTurn ? d - Turn : d;
    }

    /// <summary>Sine of an angle, scaled by 2^30.</summary>
    public static long Sin(int a)
    {
        a = Wrap(a);
        bool neg = a >= HalfTurn;
        if (neg) a -= HalfTurn;
        if (a > QuarterTurn) a = HalfTurn - a;
        int i = a / EntryStep, rest = a - i * EntryStep;
        long v = _sine[i];
        if (rest != 0) v += (long)(_sine[i + 1] - _sine[i]) * rest / EntryStep;
        return neg ? -v : v;
    }

    /// <summary>Cosine of an angle, scaled by 2^30.</summary>
    public static long Cos(int a) => Sin(Wrap((long)a + QuarterTurn));

    /// <summary>The direction of a vector (x east, y north) as an angle; 0 for the zero vector. A search in the sine table. rule: m7-space-battle §1.4</summary>
    public static int Direction(long x, long y)
    {
        if (x == 0 && y == 0) return 0;
        ulong ax = (ulong)Math.Abs(x), ay = (ulong)Math.Abs(y);
        int shift = 32 - BitOperations.LeadingZeroCount(ax | ay);
        if (shift > 0) { ax >>= shift; ay >>= shift; } // both below 2^32
        // f(i) = ax cos(i) - ay sin(i) falls from ax to -ay: the last i with f >= 0
        long X = (long)(ax >> 1), Y = (long)(ay >> 1);
        if (shift <= 0) { int up = Math.Min(-shift, 32); X = (long)(ax << up) >> 1; Y = (long)(ay << up) >> 1; } // short vectors keep their precision
        // the last such i lies between the entries of two neighbouring slopes
        bool steep = X <= Y;
        long small = steep ? X : Y, large = steep ? Y : X;
        int slope = (int)(small * Slopes / large);
        int lo = steep ? _byX[slope] : _byY[Math.Min(slope + 1, Slopes)], hi = Math.Min(steep ? _byX[Math.Min(slope + 1, Slopes)] + 1 : _byY[slope] + 1, Entries);
        while (hi - lo > 1)
        {
            int mid = (lo + hi) >> 1;
            if (X * (long)_sine[Entries - mid] - Y * (long)_sine[mid] >= 0) lo = mid; else hi = mid;
        }
        long f0 = X * (long)_sine[Entries - lo] - Y * (long)_sine[lo], f1 = X * (long)_sine[Entries - hi] - Y * (long)_sine[hi];
        long den = (f0 - f1) / EntryStep;
        int a = lo * EntryStep + (den == 0 ? 0 : (int)Math.Clamp(f0 / den, 0, EntryStep));
        // a is measured from north toward east in the first quarter; mirror for the others
        return y >= 0 ? (x >= 0 ? a : Wrap(-(long)a)) : (x >= 0 ? HalfTurn - a : HalfTurn + a);
    }

    /// <summary>Whole-number square root, rounded down. Three divisions, each doubling the digits that are right, then at most one step back. rule: m7-space-battle §1.4</summary>
    public static long Root(long v)
    {
        if (v < 2) return v < 0 ? throw new ArgumentOutOfRangeException(nameof(v)) : v;
        int up = BitOperations.LeadingZeroCount((ulong)v) & ~1;
        ulong n = (ulong)v << up; // the highest two bits are not both 0
        uint r = 1 + (uint)(n >> 62);
        r = (r << 1) + (uint)(n >> 59) / r;
        r = (r << 3) + (uint)(n >> 53) / r;
        r = (r << 7) + (uint)(n >> 41) / r;
        ulong root = (((ulong)r << 15) + (n >> 17) / r) >> (up / 2);
        while (root * root > (ulong)v) root--;
        return (long)root;
    }

    /// <summary>Length of a vector, rounded down. Both parts below 2^31 in size.</summary>
    public static long Length(long x, long y) => Root(x * x + y * y);

    /// <summary>v x f / 2^30 toward zero.</summary>
    public static long Scale(long v, long f) => Math.Abs(v) < 1L << 32 ? v * f / Unit : (long)((Int128)v * f / Unit);
}
