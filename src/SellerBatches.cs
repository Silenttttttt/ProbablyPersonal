using System;
using System.Collections.Generic;

// Who cooked it shows in the batch (1.0.102). The game gives every pill and
// powder a seller brings the same street purity (60-80%), whoever brings it,
// so it never mattered who you bought from. Now each seller has a hand of
// their own that stays with them, and it sets the odds, not the result
// (1.3.3: a sloppy cook used to be below street standard every single time,
// so with one of them as your regular chemist you never saw a decent batch).
// Everything of one kind they bring on a visit is one batch, a few points
// apart. It moves whatever band the game would use for that product (street
// pills, the nomore injector, the cut and lab-grade recipes), so a scanner is
// worth using on what you buy, and a cheap batch is a risk when you sell it on
// (chem_batches). Story characters keep the game's batches.
public static class SellerBatches
{
    private static readonly Random Rng = ModRandom.New();

    // The seller at the counter while their goods are being laid out, or null.
    private static StoreClient Seller()
    {
        PlayerStore store = PlayerStore.Instance;
        StoreClient c = store != null && store.currentClientInstance != null ? store.currentClientInstance.GetClientBlueprint() : null;
        return c != null && c.IsClientSelling() ? c : null;
    }

    // Purity points away from the game's band. On a street product (60-80%):
    // ruined 30-50, weak 44-64, street 60-80, good 72-92, near pure 82-99.
    private static readonly int[] Shifts = { -30, -16, 0, 12, 22 };

    // Chances out of 100 for each of those, by the cook's hand.
    private static readonly int[] Sloppy = { 15, 35, 38, 10, 2 };
    private static readonly int[] Ordinary = { 3, 12, 60, 20, 5 };
    private static readonly int[] Careful = { 1, 4, 35, 40, 20 };

    private const int Spread = 6;

    private sealed class Batch
    {
        public int Shift;
        public double Place; // where in the band, 0-1
    }

    // The batches of the seller at the counter, by product.
    private static StoreClient _seller;
    private static int _hand;
    private static readonly Dictionary<string, Batch> Batches = new Dictionary<string, Batch>();

    public static int Roll(int hand)
    {
        int[] odds = hand < 25 ? Sloppy : hand < 80 ? Ordinary : Careful;
        int roll = Rng.Next(100), i = 0;
        while (i < odds.Length - 1 && roll >= odds[i])
        {
            roll -= odds[i++];
        }

        return Shifts[i];
    }

    // 0-99, the same for a person every time (not string.GetHashCode, which
    // isn't promised to stay the same between runs).
    private static int Hand(string id)
    {
        uint h = 2166136261;
        foreach (char ch in id ?? "")
        {
            h = (h ^ ch) * 16777619;
        }

        return (int)(h % 100);
    }

    public static void Apply(string product, ref int min, ref int max)
    {
        StoreClient c = Seller();
        if (c == null)
        {
            return;
        }

        Person p = People.Of(c);
        if (p != null && p.Unique)
        {
            return;
        }

        if (!ReferenceEquals(c, _seller))
        {
            _seller = c;
            _hand = p != null ? Hand(p.Id) : Rng.Next(100);
            Batches.Clear();
        }

        Batch batch;
        string key = product + min;
        if (!Batches.TryGetValue(key, out batch))
        {
            Batches[key] = batch = new Batch { Shift = Roll(_hand), Place = Rng.NextDouble() };
        }

        Narrow(batch.Shift, batch.Place, ref min, ref max);
    }

    public static string Describe()
    {
        var parts = new List<string>();
        foreach (KeyValuePair<string, Batch> b in Batches)
        {
            parts.Add(b.Key + " " + b.Value.Shift);
        }

        return "hand " + _hand + ", batches " + string.Join(", ", parts.ToArray());
    }

    // The few points of the band this batch covers.
    public static void Narrow(int shift, double place, ref int min, ref int max)
    {
        int lo = Math.Max(5, Math.Min(97, min + shift));
        int hi = Math.Max(lo + 2, Math.Min(99, max + shift));
        int spread = Math.Min(Spread, hi - lo);
        min = lo + (int)Math.Round(place * (hi - lo - spread));
        max = min + spread;
    }
}

[HarmonyLib.HarmonyPatch(typeof(ChemFinisherRecipe), "SetCompositionByPurity", new[] { typeof(GameItem), typeof(int), typeof(int), typeof(int), typeof(string) })]
public static class SellerBatchPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(ref int minPurity, ref int maxPurity, string activeIngredientId)
    {
        int min = minPurity, max = maxPurity;
        ModSafety.Try("SellerBatches", () => SellerBatches.Apply(activeIngredientId, ref min, ref max));
        minPurity = min;
        maxPurity = max;
    }
}
