using System;

namespace Sightline;

/// The gameplay dice: the same numbers as `new Random(seed)`, draw for draw, with the state in fields
/// of our own so a mission save can hold it. MISSIONSAVETEST compares the two streams.
public sealed class Dice : Random
{
    int[] _s = new int[56];
    int _i, _j = 21;

    public Dice() : this(Shared.Next()) { }

    public Dice(int seed)
    {
        int mj = 161803398 - (seed == int.MinValue ? int.MaxValue : Math.Abs(seed)), mk = 1, ii = 0;
        _s[55] = mj;
        for (int i = 1; i < 55; i++)
        {
            if ((ii += 21) >= 55) ii -= 55;
            _s[ii] = mk;
            if ((mk = mj - mk) < 0) mk += int.MaxValue;
            mj = _s[ii];
        }
        for (int k = 1; k < 5; k++)
            for (int i = 1; i < 56; i++)
            {
                int n = i + 30; if (n >= 55) n -= 55;
                if ((_s[i] -= _s[1 + n]) < 0) _s[i] += int.MaxValue;
            }
    }

    /// TWINHUNT's probe: every draw with the lines that asked for it.
    internal static System.Collections.Generic.List<string> Log;

    int Draw()
    {
        if (Log != null) Log.Add(_i + " " + string.Join(" < ", System.Linq.Enumerable.Take(new System.Diagnostics.StackTrace(1, true).ToString().Split((char)10), 12)));
        if (++_i >= 56) _i = 1;
        if (++_j >= 56) _j = 1;
        int v = _s[_i] - _s[_j];
        if (v == int.MaxValue) v--;
        if (v < 0) v += int.MaxValue;
        return _s[_i] = v;
    }

    protected override double Sample() => Draw() * (1.0 / int.MaxValue);
    public override double NextDouble() => Sample();
    public override float NextSingle() { while (true) { float f = (float)Sample(); if (f < 1f) return f; } }
    public override int Next() => Draw();
    public override int Next(int max)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(max);
        return (int)(Sample() * max);
    }
    public override int Next(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(min, max);
        long range = (long)max - min;
        if (range <= int.MaxValue) return (int)(Sample() * range) + min;
        double d = Draw(); if (Draw() % 2 == 0) d = -d;
        d = (d + (int.MaxValue - 1)) / (2u * int.MaxValue - 1);
        return (int)((long)(d * range) + min);
    }
}
