using System;

// Every random source in the mod gets its own seed. A plain new Random() is
// seeded from the clock, so several created in the same instant (static
// classes loading together, or two customers queued at once) roll the exact
// same numbers: the same names, the same terms, the same lines.
// Seeds come from the high-resolution timer plus a counter: nothing here can
// throw, whatever runtime the game is on.
public static class ModRandom
{
    private static readonly object Gate = new object();
    private static Random _seeds;
    private static int _count;

    public static Random New()
    {
        lock (Gate)
        {
            if (_seeds == null)
            {
                long t = System.Diagnostics.Stopwatch.GetTimestamp() ^ DateTime.UtcNow.Ticks;
                _seeds = new Random((int)(t ^ (t >> 32)) ^ Environment.TickCount);
            }

            _count++;
            return new Random(_seeds.Next() ^ (_count * 7919));
        }
    }
}
