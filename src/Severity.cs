using System;

// How hard the mod's consequences hit, by the game's difficulty. Reputation
// already scales (the mod changes it through the game, which applies the
// difficulty's gain and loss multipliers); this covers the rest: crime filed,
// how long Security holds the shotgun, grudge prices, fear, blood money and
// the odds that someone reports you, wrecks your counter or forgives you.
public static class Severity
{
    public static double Factor
    {
        get
        {
            try
            {
                Difficulty d = Difficulty.Current;
                switch (d != null ? d.id : null)
                {
                    case Difficulty.COZY: return 0.6;
                    case Difficulty.NORMAL: return 1.0;
                    case Difficulty.HARD: return 1.25;
                    case Difficulty.CHALLENGE: return 1.5;
                    default:
                        float loss = d != null && d.rules != null ? d.rules.reputationLossMultiplier : 1f;
                        return Math.Max(0.5, Math.Min(2.0, loss));
                }
            }
            catch (Exception)
            {
                return 1.0;
            }
        }
    }

    // A cost or a length: bigger on harder games.
    public static int Scale(int value)
    {
        return (int)Math.Round(value * Factor);
    }

    // A chance that works against you, 0-100.
    public static int Against(int pct)
    {
        return Math.Max(0, Math.Min(100, (int)Math.Round(pct * Factor)));
    }

    // A chance that works for you, 0-100.
    public static int For(int pct)
    {
        return Math.Max(0, Math.Min(100, (int)Math.Round(pct / Factor)));
    }
}
