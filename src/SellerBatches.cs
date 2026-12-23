using System;

// Who cooked it shows in the batch (1.0.102). The game gives every pill and
// powder a seller brings the same street purity (60-80%), whoever brings it,
// so it never mattered who you bought from. Now each seller is a cook with a
// hand of their own that stays with them: some reliably sloppy, most street
// standard, a few careful, and anyone can turn out a bad batch now and then.
// It moves whatever band the game would use for that product (street pills,
// the nomore injector, the cut and lab-grade recipes), so a scanner is worth
// using on what you buy, and a cheap batch is a risk when you sell it on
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

    // How far this seller's batches sit from the game's band, in purity points.
    public static int Shift(StoreClient c)
    {
        Person p = People.Of(c);
        if (p != null && p.Unique)
        {
            return 0;
        }

        int hand = p != null ? Hand(p.Id) : Rng.Next(100);
        int shift = hand < 25 ? -22 : hand < 80 ? 0 : 12;
        // A bad day at the bench; careful cooks have fewer of them.
        if (Rng.Next(100) < (hand >= 80 ? 5 : 12))
        {
            shift -= 20;
        }

        return shift;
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

    public static void Apply(ref int min, ref int max)
    {
        StoreClient c = Seller();
        if (c == null)
        {
            return;
        }

        int shift = Shift(c);
        if (shift == 0)
        {
            return;
        }

        int lo = Math.Max(5, Math.Min(97, min + shift));
        int hi = Math.Max(lo + 2, Math.Min(99, max + shift));
        min = lo;
        max = hi;
    }
}

[HarmonyLib.HarmonyPatch(typeof(ChemFinisherRecipe), "SetCompositionByPurity", new[] { typeof(GameItem), typeof(int), typeof(int), typeof(int), typeof(string) })]
public static class SellerBatchPatch
{
    public static bool Prepare() { return ModPatches.Open; }

    public static void Prefix(ref int minPurity, ref int maxPurity)
    {
        int min = minPurity, max = maxPurity;
        ModSafety.Try("SellerBatches", () => SellerBatches.Apply(ref min, ref max));
        minPurity = min;
        maxPurity = max;
    }
}
